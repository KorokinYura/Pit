using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Save.Load;
using Pit.Save.Records;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Random = Unity.Mathematics.Random;

namespace Pit.Save
{
    /// <summary>
    /// Recreates a saved player state in a world whose bootstrap ran and that has no characters yet, through the same
    /// factories the simulation uses and one command buffer. Records that no longer match the content are skipped or
    /// repaired with a warning instead of failing the load; one that names an item by a former key means the item that took it
    /// over, silently (<see cref="FormerItems"/>, before anything is restored). What a save doesn't hold by design is listed in
    /// docs/architecture/guidelines/saving.md ("What is not saved"). Skill cooldowns are restored as many ticks from ready
    /// as at the save, at most the skill's longest cooldown. A group saved in a location goes back in through
    /// ReenterLocation (its fallen members stay fallen, their fall as long before the restored clock as before the saved
    /// one, with no body until the group's send lays it at the entry; a group saved with every member fallen goes back in
    /// the same way, only bodies arriving), and the watched group is watched again through an ObserveGroupRequest, as the
    /// player would ask for it. The player's own values and the ids are restored here, every other part by its restorer in
    /// Pit.Save.Load, over one <see cref="LoadContext"/>.
    /// </summary>
    public sealed class SaveLoader
    {
        /// <exception cref="InvalidOperationException">The bootstrap has not run yet, or the world already has characters.</exception>
        public SaveLoadReport Load(World world, SaveGame save)
        {
            var entities = world.EntityManager;
            entities.CompleteAllTrackedJobs();
            using (var bootstrap = new EntityQueryBuilder(Allocator.Temp).WithAll<SharedStash>().Build(entities))
            {
                if (bootstrap.IsEmpty)
                {
                    throw new InvalidOperationException("A save is loaded after the simulation's first tick, which creates the player state.");
                }
            }

            using (var characters = new EntityQueryBuilder(Allocator.Temp).WithAll<Character>().Build(entities))
            {
                if (!characters.IsEmpty)
                {
                    throw new InvalidOperationException("A save is loaded only into a world without characters.");
                }
            }

            var warnings = new List<string>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            try
            {
                Run(new LoadContext(entities, commands, warnings, save.Tick), save);
                commands.Playback(entities);
            }
            finally
            {
                commands.Dispose();
            }

            return new SaveLoadReport(warnings);
        }

        private void Run(LoadContext context, SaveGame save)
        {
            // Only a save from before any location was closed, and so from before the training, has no list of the opened ones; one without a character begins a new game, whatever its age.
            bool isOld = save.OpenedLocations == null && save.Characters.Count > 0;
            var characters = new CharacterRestorer(context, isOld);
            var stash = new StashRestorer(context);
            var owed = new OwedSteps(context, save, isOld);
            var quests = new QuestRestorer(context, owed, isOld);
            var groups = new GroupRestorer(context);

            new FormerItems(context.Content).Replace(save);
            int activeCharacterLimit = RestorePlayer(context, save);
            context.IndexInstances(save.Instances);
            context.ReserveCharacterIds(save.Characters);
            foreach (var character in save.Characters)
            {
                characters.RestoreCharacter(character);
            }

            RestoreWallet(context, save, owed);
            owed.MakeUpRewards(save);
            stash.RestoreStash(save.Stash);
            stash.RestoreBuyback(save.Buyback);
            quests.RestoreQuests(save);
            new RecipeRestorer(context).RestoreLearned(save);
            new DiscoveryRestorer(context).RestoreDiscoveries(save);
            groups.RestoreGroups(save, activeCharacterLimit);
            new LocationRestorer(context).RestoreOpened(save, groups.EnteredLocations, groups.HasHubGroup || context.HasCharacterLeft, groups.HasBroughtHome);
            RestorePersistentIds(context, save.NextPersistentId);
        }

        /// <summary>Restores the clock and the random state, and returns the restored active character limit.</summary>
        private int RestorePlayer(LoadContext context, SaveGame save)
        {
            context.Commands.SetComponent(context.GetSingletonEntity<SimClock>(), new SimClock { Tick = save.Tick });
            if (save.RandomState == 0)
            {
                context.Warn("The saved random state is invalid; the current one is kept.");
            }
            else
            {
                context.Commands.SetComponent(context.GetSingletonEntity<SimRandom>(), new SimRandom { Value = new Random { state = save.RandomState } });
            }

            int activeCharacterLimit = Math.Max(save.ActiveCharacterLimit, context.Config.StartingActiveCharacterLimit);
            context.Commands.SetComponent(context.GetSingletonEntity<ActiveCharacterLimit>(), new ActiveCharacterLimit { Value = activeCharacterLimit });
            return activeCharacterLimit;
        }

        /// <summary>
        /// Restores the wallet, with the owed free hires in a save that knows none. As many were ever hired as the save says,
        /// but never fewer than the characters loaded; without a character the count starts again, as the game does.
        /// </summary>
        private void RestoreWallet(LoadContext context, SaveGame save, OwedSteps owed)
        {
            if (save.Gold < 0)
            {
                context.Warn($"The saved gold {save.Gold} is negative; it is loaded as 0.");
            }

            if (save.FreeHires < 0)
            {
                context.Warn($"The saved free hires {save.FreeHires} are negative; they are loaded as 0.");
            }

            context.Commands.SetComponent(context.GetSingletonEntity<PlayerWallet>(), new PlayerWallet
            {
                Gold = Math.Max(0, save.Gold),
                FreeHires = Math.Max(0, save.FreeHires ?? owed.FreeHires),
                HiredCount = context.CharacterCount == 0 ? 0 : Math.Max(save.HiredCount ?? 0, context.CharacterCount),
            });
        }

        /// <summary>
        /// Continues the allocator after every loaded id and gives the entities the world made before the load (its
        /// first tick's enemies, if no location starts frozen) fresh ids after them, so no two entities share one.
        /// </summary>
        private void RestorePersistentIds(LoadContext context, ulong savedNextId)
        {
            ulong next = Math.Max(Math.Max(savedNextId, 1UL), context.NextFreeId);
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<PersistentId>().Build(context.Entities);
            using var existing = query.ToEntityArray(Allocator.Temp);
            using var existingIds = query.ToComponentDataArray<PersistentId>(Allocator.Temp);
            foreach (int index in Enumerable.Range(0, existing.Length).OrderBy(i => existingIds[i].Value))
            {
                context.Commands.SetComponent(existing[index], new PersistentId { Value = next++ });
            }

            context.Commands.SetComponent(context.GetSingletonEntity<PersistentIdAllocator>(), new PersistentIdAllocator { NextValue = next });
        }
    }
}
