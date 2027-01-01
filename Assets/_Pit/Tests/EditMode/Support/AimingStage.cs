using System;
using System.Linq;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The bottom bar (<see cref="BottomBarStage"/>) with the field under it: two warriors on manual control in the arena, the
    /// first, who is selected, in its middle, their units drawn, the camera on them, the world's clicks and the aimed skill's
    /// shape. Each has the test's skills in its first slots; the circle's costs mana.
    /// </summary>
    public sealed class AimingStage : IDisposable
    {
        /// <summary>Sweep: a cone.</summary>
        public const int Cone = 0;
        /// <summary>Blast: a circle, no shot.</summary>
        public const int Circle = 1;
        /// <summary>Spin: every enemy around its user, so not aimed.</summary>
        public const int Around = 2;
        /// <summary>Spark: a blow at one enemy within 0.5.</summary>
        public const int Plain = 3;
        /// <summary>A shot that bursts: a circle a wall can stand in the way of.</summary>
        public const int Shot = 4;
        /// <summary>For the group, so nothing is pointed at.</summary>
        public const int Cry = 5;
        /// <summary>A shot at one enemy within <see cref="ShotRange"/>, which a wall can stand in the way of.</summary>
        public const int Arrow = 6;
        /// <summary>A heal for one ally within <see cref="MendRange"/>.</summary>
        public const int Mend = 7;
        /// <summary>The resurrection's slot, once <see cref="ArmToRaise"/> put it there.</summary>
        public const int RaiseSlot = 8;
        /// <summary>The resurrection scroll's.</summary>
        public const int ScrollSlot = 9;
        /// <summary>The mana transfer's slot, in <see cref="Cry"/>'s place, once <see cref="ArmToGive"/> put it there.</summary>
        public const int GiveSlot = Cry;
        public const float PlainRange = 0.5f;
        public const float ShotRange = 4f;
        public const float MendRange = 3f;

        /// <summary>How the slot being aimed is pressed again.</summary>
        public enum Again
        {
            KeyOnTarget = 0,
            KeyOnGround = 10,
            KeyOverUi = 20,
            /// <summary>A left click on the slot, so the mouse is over the UI.</summary>
            SlotClick = 30,
        }

        private readonly string[] _skills = { AreaContent.Sweep, AreaContent.Blast, AreaContent.Spin, "spark", ShootContent.Shoot, "battle_cry", "arrow", "mend" };

        /// <param name="change">Changes the content before the world is made.</param>
        /// <param name="hasWall">
        /// One blocked cell of the arena, two to the right of the middle one: it stands in the way of a shot from
        /// <see cref="Center"/> along the x axis.
        /// </param>
        /// <param name="heroes">At least two; those past the second stand at the entry.</param>
        public AimingStage(Action<ContentDefinitions>? change = null, bool hasWall = false, int heroes = 2)
        {
            var content = new ShootContent().Add(new AreaContent().Add(new TestContent().Create()), range: ShotRange);
            Skill(content, ShootContent.Shoot).AreaRadius = 1f;
            Skill(content, AreaContent.Blast).ManaCost = 10;
            content.Skills.Add(new SkillDefinition { Key = "arrow", Target = SkillTarget.Enemy, Range = ShotRange, CooldownTicks = 10, DamagePercent = 100, ProjectileSpeed = 12f });
            content.Skills.Add(new SkillDefinition { Key = "mend", Target = SkillTarget.Ally, Range = MendRange, CooldownTicks = 30, HealPercent = 10 });
            if (hasWall)
            {
                content.Locations.Find(location => location.Key == "arena").BlockedCells.Add(new int2(7, 5));
            }

            change?.Invoke(content);
            Bar = new BottomBarStage(heroes: heroes, content: content);
            try
            {
                foreach (var hero in Bar.Heroes)
                {
                    Sim.SetControlMode(hero, ControlMode.Manual);
                    // They do only what the player says.
                    Sim.SetAutoAttack(hero, false);
                    for (int i = 0; i < _skills.Length; i++)
                    {
                        Sim.SetKnownLevel(hero, _skills[i], 1);
                        Bar.SetSlot(hero, i, skillKey: _skills[i]);
                    }
                }

                Sim.Teleport(Hero, Center);
                Sim.Teleport(Bar.Heroes[1], new float2(1.5f, 8.5f));
                // The walls join the physics world in the second tick.
                Sim.Tick(3);
                var projection = Bar.Projection;
                Camera = new CameraRig(Rig.Scene, Rig.Config, Bar.Selection, Bar.Units, Bar.Watched, projection, Rig.Assets);
                Orders = new PlayerOrders(Bar.Pointer, Rig.CreateHubPointer(Sim, Bar.Watched, Bar.Clock, projection), Rig.CreateNpcPointer(Sim, Bar.Watched, projection), Rig.CreatePassagePointer(Sim, Bar.Watched, projection), Bar.OverUi, Bar.Selection, Bar.CharacterOrders, Camera, new BuildingOpeners(), new HoveredBuilding(), new HoveredPassage(), Aiming, Bar.Strike);
                Shape = new AimShape(Bar.AimedPlaces, projection, Rig.Scene, Rig.Config, Rig.Destroyer);
                Rig.Scene.Camera.transform.position = Rig.Scene.ViewRoot.TransformPoint(projection.ToView(Center)) + new Vector3(0f, 0f, -10f);
                Rig.Scene.Camera.orthographicSize = 6f;
                Draw();
                Draw();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>The last frame's time.</summary>
        public float Now { get; private set; } = 100f;

        /// <summary>The middle of the arena, where the hero stands.</summary>
        public float2 Center { get; } = new float2(5.5f, 5.5f);

        public BottomBarStage Bar { get; }

        public SimTestWorld Sim => Bar.Sim;

        public PresentationRig Rig => Bar.Rig;

        public Entity Hero => Bar.Hero;

        public Aiming Aiming => Bar.Aiming;

        /// <summary>The world's clicks.</summary>
        public PlayerOrders Orders { get; } = null!;

        /// <summary>What a selection makes follow; no frame moves it.</summary>
        public CameraRig Camera { get; } = null!;

        public AimShape Shape { get; } = null!;

        /// <summary>
        /// One frame, by default a second after the last, so that units are drawn where they stand. As in the game the shape is
        /// drawn before the bar: an aiming the bar ends is drawn for the last time in that frame.
        /// </summary>
        public void Draw(float seconds = 1f)
        {
            Now += seconds;
            Aiming.Observe(Now);
            Bar.Observe(Now);
            Bar.Units.Sync(Now);
            Shape.Sync();
            Bar.DrawBar(Now);
        }

        /// <summary>
        /// The hero gets the staff, the resurrection and one scroll, with both on its bar, and a frame is drawn; the stage's content
        /// has them (<see cref="ReviveContent"/>).
        /// </summary>
        public void ArmToRaise()
        {
            Sim.Equip(Hero, ReviveContent.Staff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Sim.Give(Hero, ReviveContent.Scroll, 1);
            Sim.SetKnownLevel(Hero, ReviveContent.Resurrection, 1);
            Bar.SetSlot(Hero, RaiseSlot, skillKey: ReviveContent.Resurrection);
            Bar.SetSlot(Hero, ScrollSlot, itemKey: ReviveContent.Scroll);
            Draw();
        }

        /// <summary>
        /// The hero gets the skill that gives mana to an ally, on its bar, and these know it too, at a level of their own; a frame is
        /// drawn. The stage's content has the skill (<see cref="ManaTransferContent"/>).
        /// </summary>
        public void ArmToGive(params Entity[] knowers)
        {
            Sim.SetKnownLevel(Hero, ManaTransferContent.Transfer, 1);
            foreach (var knower in knowers)
            {
                Sim.SetKnownLevel(knower, ManaTransferContent.Transfer, 2);
            }

            Bar.SetSlot(Hero, GiveSlot, skillKey: ManaTransferContent.Transfer);
            Draw();
        }

        /// <summary>The characters die at these places and lie still.</summary>
        public void Fall(params (Entity Character, float2 Place)[] dead)
        {
            foreach (var (character, place) in dead)
            {
                Sim.Teleport(character, place);
                Sim.RequestDamage(character, 100000);
            }

            Sim.Tick();
            Draw();
            Draw();
        }

        /// <summary>An enemy at this place of the arena, drawn where it stands; nobody decides anything, so it stays there.</summary>
        public Entity AddRat(float2 localPosition)
        {
            var rat = Sim.SpawnEnemy("rat", "arena", localPosition);
            Sim.Tick();
            Draw();
            Draw();
            return rat;
        }

        /// <summary>The unit goes to this place of the arena and is drawn there.</summary>
        public void Move(Entity unit, float2 localPosition)
        {
            Sim.Teleport(unit, localPosition);
            Sim.Tick();
            Draw();
            Draw();
        }

        /// <summary>What the line over the bar says; null when it is hidden.</summary>
        public string? Reason => Bar.View.Rejection.activeSelf ? Bar.View.RejectionText.text : null;

        /// <summary>The mouse goes to a point of the location's ground.</summary>
        public void PointAt(float2 localPosition)
        {
            Orders.Hover(OnScreen(localPosition));
        }

        /// <summary>Presses a slot's key.</summary>
        public void Press(int slot)
        {
            Bar.Controller.UseSlot(slot);
        }

        /// <summary>
        /// The slot is pressed to aim and twice more, with a frame of a few milliseconds after each press or all in one; then a frame is
        /// drawn and the mouse is off the UI.
        /// </summary>
        /// <param name="target">The screen point the slot could be used at.</param>
        public void PressAgainAndAgain(int slot, Again again, Vector2 target, bool isOneFrame)
        {
            Bar.OverUi.IsOver = again == Again.KeyOverUi || again == Again.SlotClick;
            Orders.Hover(again == Again.KeyOnGround ? OnScreen(Center + new float2(3f, -3f)) : target);
            for (int i = 0; i < 3; i++)
            {
                if (again == Again.SlotClick)
                {
                    Bar.Click(Bar.View.Slots[slot]);
                }
                else
                {
                    Press(slot);
                }

                if (!isOneFrame)
                {
                    Draw(0.004f);
                }
            }

            Draw(0.004f);
            Bar.OverUi.IsOver = false;
        }

        /// <summary>Aims a slot's skill at a point of the location's ground, and draws.</summary>
        public void Aim(int slot, float2 localPosition)
        {
            Press(slot);
            PointAt(localPosition);
            Draw();
        }

        public Vector2 OnScreen(float2 localPosition)
        {
            return Rig.ToScreen(Bar.Projection.ToView(localPosition));
        }

        /// <summary>Where a unit's drawn body is on the screen.</summary>
        public Vector2 BodyOnScreen(Entity unit)
        {
            foreach (var visible in Bar.Units.Visible)
            {
                if (visible.Entity == unit)
                {
                    return Rig.ToScreen(visible.PickBounds.center);
                }
            }

            throw new InvalidOperationException($"{unit} is not drawn.");
        }

        /// <summary>A screen point on the drawn bodies of all these units.</summary>
        public Vector2 SharedOnScreen(params Entity[] units)
        {
            var bodies = Bar.Units.Visible.Where(visible => units.Contains(visible.Entity)).Select(visible => visible.PickBounds).ToArray();
            var shared = Rect.MinMaxRect(bodies.Max(body => body.xMin), bodies.Max(body => body.yMin), bodies.Min(body => body.xMax), bodies.Min(body => body.yMax));
            if (bodies.Length != units.Length || shared.width <= 0f || shared.height <= 0f)
            {
                throw new InvalidOperationException($"No point is on all of them: {shared}.");
            }

            return Rig.ToScreen(shared.center);
        }

        /// <summary>What a dead character's body, as it is drawn, takes up in the view root's space.</summary>
        public Rect FallenBounds(Entity character)
        {
            var bounds = FallenView(character).Body.bounds;
            var root = Rig.Scene.ViewRoot;
            var min = root.InverseTransformPoint(bounds.min);
            var max = root.InverseTransformPoint(bounds.max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>The middle of a dead character's drawn figure on the screen.</summary>
        public Vector2 FallenOnScreen(Entity character)
        {
            return Rig.ToScreen(Rig.FigureMiddle(FallenView(character)));
        }

        /// <summary>Whether a screen point is on a dead character's drawn figure.</summary>
        public bool IsOnFigure(Entity character, Vector2 screenPosition)
        {
            var view = FallenView(character);
            var point = Rig.Scene.ViewRoot.InverseTransformPoint(Rig.Scene.Camera.ScreenToWorldPoint(screenPosition)) - view.Position;
            return new SpriteFigures().Contains(view.Body.sprite, new Vector2(point.x * view.Layers.localScale.x, point.y));
        }

        /// <summary>The view a dead character's body is drawn with.</summary>
        public UnitView FallenView(Entity character)
        {
            if (!Bar.Bodies.TryGetViewOf(character, out var view))
            {
                throw new InvalidOperationException($"The body of {character} is not drawn.");
            }

            return view;
        }

        /// <summary>The hero's slot, a skill's or the scroll's, can be used again only after this many ticks.</summary>
        public void Cool(int slot, uint ticks)
        {
            var skill = Sim.EntityManager.GetBuffer<SkillBarSlot>(Hero, true)[slot].SkillId;
            new SkillCooldownEditor(Sim.EntityManager.GetBuffer<SkillCooldown>(Hero)).SetReadyTick(skill.IsNone ? new ContentId(ReviveContent.ReadScroll) : skill, Sim.CurrentTick + ticks);
        }

        /// <summary>The hero's bag loses its scrolls, as if used up; their slot stays.</summary>
        public void TakeScrolls()
        {
            var bag = Sim.EntityManager.GetBuffer<InventorySlot>(Hero);
            for (int i = 0; i < bag.Length; i++)
            {
                bag[i] = bag[i].ItemId == new ContentId(ReviveContent.Scroll) ? default : bag[i];
            }
        }

        public void Dispose()
        {
            Shape?.Dispose();
            Bar.Dispose();
        }

        private SkillDefinition Skill(ContentDefinitions content, string key)
        {
            return content.Skills.Find(skill => skill.Key == key);
        }
    }
}
