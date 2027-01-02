namespace Pit.Sim.Content
{
    public enum ItemKind
    {
        Resource = 0,
        Equipment = 10,
        Consumable = 20,
        Scroll = 30,
        /// <summary>A stackable part of one specific item (a long sword blade), obtained from drops; a crafting ingredient.</summary>
        Part = 40,
        /// <summary>Teaches a learnable skill; one is used up when the skill is learned.</summary>
        SkillBook = 50,
        /// <summary>A drop good only sold to the shop or brought to a quest that asks for it; no use, no crafting, no equipment.</summary>
        Trophy = 60,
        /// <summary>Teaches the player one recipe (<see cref="ItemBlob.TaughtRecipeId"/>); one is used up when it is learned.</summary>
        Recipe = 70,
        /// <summary>Opens one boss location (<see cref="LocationBlob.KeyItemId"/>); one is used up by every entry. Never sold or bought, used or crafted with.</summary>
        BossKey = 80,
    }
}
