using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SealCatapult.Progress
{
    /// <summary>
    /// Castles without end (user 16/11: "vô hạn thành và nhiều màn như CPC"): every level after the hand-made ones is
    /// built here from the same pieces the hand-made levels use (towers, pillars, arches, plateaus, caves, gates, TNT,
    /// bumpers). A castle is one CPC-style map of <see cref="PerCastle"/> levels played in order (user 16/11: "thiết kế
    /// cho t nhiêu đó màn trong 1 thành như cpc"): every tenth level is a caged-pup rescue against a boss, two fish bonus
    /// levels, and the castle's big boss last. The seed is the level's place, so a level is the same every time.
    /// Difficulty grows with the castle and with the slot inside it: more bears, more of them required, fewer spare
    /// pups, more helmets and stone, more caves, gates and TNT.
    /// </summary>
    public static class LevelGenerator
    {
        public const int PerCastle = 41;   // user 17/11: "mỗi thành có 41 màn": a cage every 10 levels (10, 20, 30, 40) and the castle boss at 41
        public const int FinalSlot = PerCastle - 1;
        const int CageEvery = 10;

        /// <summary>What kind of level a slot holds: a cage boss every tenth (the last is the castle's own boss) and the
        /// fish bonus at 15 and 35.</summary>
        public static LevelKind KindForSlot(int slot) =>
            slot == FinalSlot || slot % CageEvery == CageEvery - 1 ? LevelKind.Boss
            : slot == 14 || slot == 34 ? LevelKind.Bonus : LevelKind.Normal;
        const float C = LevelBlueprint.Cube;
        const float Deep = Attack.AttackPhase.CaveDepth;
        const int MaxBears = 10;

        /// <summary>The level at <paramref name="slot"/> (0-based) of <paramref name="castle"/> (0-based; castle 1 is
        /// Glacier River, whose first six levels are hand-made).</summary>
        public static LevelBlueprint Build(int castle, int slot)
        {
            var rng = new System.Random(castle * 7919 + slot * 104729 + 17);
            // Grows by 1 every 10 levels (6 per castle). The generated levels start after the 18 hand-made ones (d ≈ 1.8),
            // whose last ask 4–5 bears of 7–8 pups.
            float d = castle * 4f + slot / 10f;
            int zone = (castle * 3 + slot / 14) % 3;   // the palette changes island by island along the map
            switch (KindForSlot(slot))
            {
                case LevelKind.Bonus: return Bonus(rng, zone);
                case LevelKind.Boss: return Boss(rng, zone, d, slot == FinalSlot, castle, slot);
                default: return Normal(rng, zone, d, castle, slot);
            }
        }

        /// <summary>The arena shapes CPC's missions are built from (video study 02/12: every mission has one shape you
        /// remember it by). Hills is the breather after a cage; Cave and Gate keep the hidden-chamber and button-gate ideas.</summary>
        public enum Shape { Hills, Arch, TFrame, Stairs, Overhang, IceHouse, Table, TwoStorey, Battlements, Pillars, Shelter, Cave, Gate, Bridge }

        /// <summary>Each castle's own shapes, in map order, picked to suit its map painting (WorldTheme order: Frost Bay,
        /// canyon, forest, harbour, caves, volcano, blossom, palace, tundra, throne). Slot 0 of every ten is the Hills
        /// breather; slots 1–8 play this list, shifted by 3 every ten so a shape never sits on the same stone twice.</summary>
        static readonly Shape[][] Playlists =
        {
            new[] { Shape.Arch, Shape.TFrame, Shape.IceHouse, Shape.Table, Shape.Battlements, Shape.Cave, Shape.Stairs, Shape.Gate },
            new[] { Shape.Pillars, Shape.Stairs, Shape.Overhang, Shape.Bridge, Shape.TFrame, Shape.Cave, Shape.Pillars, Shape.Gate },
            new[] { Shape.Bridge, Shape.TwoStorey, Shape.Table, Shape.IceHouse, Shape.Arch, Shape.Overhang, Shape.Cave, Shape.Pillars },
            new[] { Shape.Bridge, Shape.Overhang, Shape.Table, Shape.Gate, Shape.TwoStorey, Shape.Bridge, Shape.Stairs, Shape.Battlements },
            new[] { Shape.Shelter, Shape.Cave, Shape.Overhang, Shape.IceHouse, Shape.Shelter, Shape.TFrame, Shape.Cave, Shape.Pillars },
            new[] { Shape.Stairs, Shape.Pillars, Shape.Shelter, Shape.Gate, Shape.Stairs, Shape.Table, Shape.Overhang, Shape.Bridge },
            new[] { Shape.Arch, Shape.IceHouse, Shape.TwoStorey, Shape.Table, Shape.Arch, Shape.Battlements, Shape.Cave, Shape.Overhang },
            new[] { Shape.Battlements, Shape.TwoStorey, Shape.Gate, Shape.Arch, Shape.Battlements, Shape.TFrame, Shape.IceHouse, Shape.Shelter },
            new[] { Shape.IceHouse, Shape.Battlements, Shape.Stairs, Shape.Table, Shape.Overhang, Shape.Gate, Shape.Arch, Shape.Pillars },
            new[] { Shape.TwoStorey, Shape.Gate, Shape.Shelter, Shape.Battlements, Shape.Bridge, Shape.Pillars, Shape.TFrame, Shape.Cave },
        };

        /// <summary>The shape a normal level is built on: fixed by its castle and its stone on the map.</summary>
        public static Shape ShapeFor(int castle, int slot)
        {
            if (slot % CageEvery == 0) return Shape.Hills;
            var list = Playlists[castle % Playlists.Length];
            return list[(slot % CageEvery - 1 + slot / CageEvery * 3) % list.Length];
        }

        /// <summary>What a template is building: the blueprint, the dice, and how many bears it placed (sheltered ones
        /// only count toward Perfect, never toward the pass).</summary>
        sealed class Ctx
        {
            public LevelBlueprint b;
            public System.Random rng;
            public float d, helmet, stone;
            public int bears, sheltered;

            public float J(float r) => ((float)rng.NextDouble() * 2f - 1f) * r;
            public float R(float a, float e) => a + (float)rng.NextDouble() * (e - a);
            public BlockMaterial Mat => Roll(rng, stone) ? BlockMaterial.Stone : BlockMaterial.Ice;

            /// <summary>A bear; a guard may wear a helmet. Sheltered: under a roof, reachable only by breaking or bouncing in.</summary>
            public void Bear(float x, float y, BearMood mood = BearMood.Guard, bool shelter = false)
            {
                b.Bear(x, y, helmet: mood == BearMood.Guard && Roll(rng, helmet), mood: mood);
                bears++;
                if (shelter) sheltered++;
            }
        }

        static LevelBlueprint Normal(System.Random rng, int zone, float d, int castle, int slot)
        {
            var k = new Ctx
            {
                b = new LevelBlueprint(0).Zone(zone), rng = rng, d = d,
                helmet = Mathf.Min(0.6f, 0.1f + 0.06f * d), stone = Mathf.Min(0.4f, 0.05f * d),
            };
            var shape = ShapeFor(castle, slot);
            switch (shape)
            {
                case Shape.Hills: Hills(k); break;
                case Shape.Arch: Arch(k); break;
                case Shape.TFrame: TFrame(k); break;
                case Shape.Stairs: Stairs(k); break;
                case Shape.Overhang: Overhang(k); break;
                case Shape.IceHouse: IceHouse(k); break;
                case Shape.Table: Table(k); break;
                case Shape.TwoStorey: TwoStorey(k); break;
                case Shape.Battlements: Battlements(k); break;
                case Shape.Pillars: Pillars(k); break;
                case Shape.Shelter: Shelter(k); break;
                case Shape.Cave: Cave(k); break;
                case Shape.Gate: GateLevel(k); break;
                default: Bridge(k); break;
            }
            Extras(k, shape);

            var b = k.b;
            if (shape != Shape.Gate && rng.NextDouble() < Mathf.Min(0.4f, 0.15f + 0.04f * d))
            {
                // Above whatever stands under it (a tall tower or a pillar lookout reaches 5.8), or not at all.
                float x = 5f + (float)rng.NextDouble() * 4f;
                float y = Mathf.Max(4.6f, TopNear(b, x) + BumperClear);
                if (y <= 5.6f) b.Bumper(x, y);
            }
            // The three launch styles take turns along the map (user 16/11): mostly the swing, a bungee and a drop now
            // and then.
            if (slot % 5 == 2) b.Bungee();
            else if (slot % 5 == 4) b.Drop();

            // CPC asks for about two thirds of the bears early and nearly all later; sheltered bears are for Perfect only.
            int spareBears = d < 3f ? 3 : d < 6f ? 2 : d < 10f ? 1 : 0;
            int exposed = k.bears - k.sheltered;
            int required = Mathf.Clamp(k.bears - spareBears, Mathf.Min(3, exposed), exposed);
            int sparePups = Mathf.Max(1, 3 - (int)(d / 2f));
            b.puffers = Mathf.Clamp(required + sparePups, 5, 10);
            return b.Need(required);
        }

        // ---------- the shapes (arena units: x 0.6 cliff foot … 13 right edge, y 0 floor; a bear is ~0.85 wide, 1.4 tall) ----------

        /// <summary>CPC missions 1 and 11: two rolling hills, bears on the crests and in the dip.</summary>
        static void Hills(Ctx k)
        {
            float h1 = k.R(1.2f, 1.8f), h2 = k.R(1.6f, 2.4f);
            k.b.Ramp(1.4f, 0f, 1.1f, h1, true).Rock(3.4f, 0f, 1.8f, h1).Ramp(4.3f, 0f, 1.1f, h1, false);
            k.Bear(3.0f, h1, BearMood.Eat);
            k.Bear(3.95f, h1);
            k.Bear(6.3f, 0f, BearMood.Eat);
            k.b.Ramp(7.4f, 0f, 1.1f, h2, true).Rock(9.7f, 0f, 2.4f, h2).Ramp(10.9f, 0f, 1.1f, h2, false);
            k.Bear(9.2f, h2);
            k.Bear(10.2f, h2);
            k.Bear(12.6f, 0f, BearMood.Sleep);
        }

        /// <summary>CPC missions 2 and 12: an ice gateway, bears on the beam and two sheltered under it.</summary>
        static void Arch(Ctx k)
        {
            float x0 = 4.4f + k.J(0.3f);
            int n = k.rng.Next(2, 4);
            k.b.Cubes(x0, 0f, n, k.Mat).Cubes(x0 + 3.2f, 0f, n, k.Mat).Row(x0, n * C, 5)
                .Wedge(x0 - C, n * C, true).Wedge(x0 + 4f, n * C, false);
            k.Bear(x0 + 0.8f, (n + 1) * C);
            k.Bear(x0 + 2.4f, (n + 1) * C);
            k.Bear(x0 + 1.0f, 0f, BearMood.Eat, shelter: true);
            k.Bear(x0 + 2.3f, 0f, BearMood.Sleep, shelter: true);
            float h = k.R(1.8f, 2.6f);
            k.b.Pillar(2.0f, h);
            k.Bear(2.0f, h);
            k.Bear(10.0f, 0f, BearMood.Eat);
            k.b.Cubes(11.8f, 0f, 2, k.Mat);
            k.Bear(11.8f, C * 2);
        }

        /// <summary>CPC mission 3: a tall ice column with beams branching off like an F.</summary>
        static void TFrame(Ctx k)
        {
            float cx = 4.0f + k.J(0.2f);
            k.b.Cubes(cx, 0f, 6, k.Mat).Row(cx + C, 5 * C, 3).Row(cx + C, 2 * C, 2).Wedge(cx - C, 0f, true);
            k.Bear(cx + 1.2f, 6 * C);
            k.Bear(cx + 2.2f, 6 * C);
            k.Bear(cx + 1.4f, 3 * C, BearMood.Eat);
            k.Bear(cx + 1.2f, 0f, BearMood.Sleep, shelter: true);
            if (k.d >= 3f) k.Bear(cx, 6 * C);
            k.b.Rock(10.4f, 0f, 2.6f, 1f).Cubes(9.8f, 1f, 2, k.Mat);
            k.Bear(9.8f, 1f + C * 2);
            k.Bear(10.9f, 1f, BearMood.Eat);
            k.Bear(2.0f, 0f);
        }

        /// <summary>CPC mission 4: rock steps climbing across the arena, a bear on every step.</summary>
        static void Stairs(Ctx k)
        {
            bool up = k.rng.NextDouble() < 0.5;
            for (int i = 0; i < 4; i++)
            {
                float x = up ? 2.4f + i * 2.2f : 10.8f - i * 2.2f, h = 0.8f * (i + 1);
                k.b.Rock(x, 0f, 2.2f, h);
                if (i == 1) { k.b.Cubes(x + (up ? 0.6f : -0.6f), h, 1, k.Mat); k.Bear(x - (up ? 0.4f : -0.4f), h, BearMood.Eat); }
                else k.Bear(x, h);
            }
            if (up) { k.Bear(11.4f, 0f, BearMood.Sleep); k.Bear(12.6f, 0f, BearMood.Eat); }
            else { k.Bear(1.8f, 0f, BearMood.Sleep); k.Bear(12.6f, 0f, BearMood.Eat); }
        }

        /// <summary>CPC mission 5: rock ledges jutting out from both sides, bears on them and sheltered under them.</summary>
        static void Overhang(Ctx k)
        {
            k.b.Ledge(1.2f, 3.6f, 4.4f, 0.9f);   // from x -1.0, inside the left cliff: the ledge grows out of it as in CPC (2.0 wide 2.8 floated free)
            k.Bear(2.2f, 3.6f);
            k.Bear(1.6f, 0f, BearMood.Sleep, shelter: true);
            k.b.Cubes(6.4f, 0f, 3, k.Mat).Wedge(5.6f, 0f, true).Wedge(7.2f, 0f, false);
            k.Bear(6.4f, 3 * C);
            k.Bear(8.5f, 0f, BearMood.Eat);
            float top = 4f + k.J(0.3f);
            k.b.Ledge(11.6f, top, 3f, 1f);
            k.Bear(11.0f, top);
            k.Bear(12.1f, top, BearMood.Eat);
            if (k.d >= 2f) k.Bear(11.5f, 0f, shelter: true);
        }

        /// <summary>CPC mission 6: an ice house with a stepped roof, two bears shut inside, one on the peak.</summary>
        static void IceHouse(Ctx k)
        {
            float cx = 6.6f + k.J(0.3f);
            k.b.Cubes(cx - 1.6f, 0f, 2, k.Mat).Cubes(cx + 1.6f, 0f, 2, k.Mat).Row(cx - 1.6f, 2 * C, 5)
                .Row(cx - C, 3 * C, 3).Wedge(cx - 1.6f, 3 * C, true).Wedge(cx + 1.6f, 3 * C, false)
                .Cubes(cx, 4 * C, 1).Wedge(cx - C, 4 * C, true).Wedge(cx + C, 4 * C, false);
            k.Bear(cx - 0.6f, 0f, BearMood.Eat, shelter: true);
            k.Bear(cx + 0.6f, 0f, BearMood.Sleep, shelter: true);
            k.Bear(cx, 5 * C);
            float h = k.R(2.2f, 3f);
            k.b.Pillar(2.0f, h);
            k.Bear(2.0f, h);
            k.Bear(cx + 2.8f, 0f, BearMood.Sleep);
            k.Bear(12.2f, 0f);
        }

        /// <summary>CPC mission 7: an ice table, bears on the top and two sheltered under the overhang.</summary>
        static void Table(Ctx k)
        {
            float c = 5.4f + k.J(0.3f);
            k.b.Cubes(c, 0f, 3, k.Mat).Row(c - 1.6f, 3 * C, 5);
            k.Bear(c - 1.2f, 4 * C);
            k.Bear(c + 1.2f, 4 * C);
            if (k.d >= 2f) k.Bear(c, 4 * C, BearMood.Eat);
            k.Bear(c - 1.2f, 0f, BearMood.Eat, shelter: true);
            k.Bear(c + 1.2f, 0f, BearMood.Sleep, shelter: true);
            float h = k.R(2.2f, 3.2f);
            k.b.Pillar(10.0f, h);
            k.Bear(10.0f, h);
            k.Bear(11.8f, 0f, BearMood.Eat);
            if (k.d >= 3f) k.Bear(1.8f, 0f);
        }

        /// <summary>CPC mission 8: a two-storey ice house, bears upstairs and two downstairs between the columns.</summary>
        static void TwoStorey(Ctx k)
        {
            float x0 = 4.0f + k.J(0.2f);
            k.b.Cubes(x0, 0f, 2, k.Mat).Cubes(x0 + 2.4f, 0f, 2, k.Mat).Cubes(x0 + 4.8f, 0f, 2, k.Mat).Row(x0, 2 * C, 7);
            k.Bear(x0 + 0.6f, 3 * C);
            k.Bear(x0 + 2.0f, 3 * C, BearMood.Eat);
            k.Bear(x0 + 3.4f, 3 * C);
            if (k.d >= 2f) k.Bear(x0 + 4.6f, 3 * C);
            k.Bear(x0 + 1.2f, 0f, BearMood.Sleep, shelter: true);
            k.Bear(x0 + 3.6f, 0f, BearMood.Eat, shelter: true);
            k.b.Cubes(2.0f, 0f, 1, BlockMaterial.Snow);
            k.Bear(2.0f, C, BearMood.Eat);
            k.Bear(11.6f, 0f);
        }

        /// <summary>CPC mission 9: a crenellated ice wall on a rock plinth, bears between the teeth, a watchtower.</summary>
        static void Battlements(Ctx k)
        {
            k.b.Rock(7.2f, 0f, 6.4f, C).Row(4.4f, C, 8).Cubes(4.4f, 2 * C, 1, k.Mat).Cubes(6.8f, 2 * C, 1, k.Mat).Cubes(9.2f, 2 * C, 1, k.Mat);
            k.Bear(5.6f, 2 * C);
            k.Bear(8.0f, 2 * C, BearMood.Eat);
            k.Bear(6.8f, 3 * C);
            if (k.d >= 2f) k.Bear(4.4f, 3 * C);
            k.b.Cubes(12.0f, 0f, 3, k.Mat).Wedge(11.2f, 0f, true);
            k.Bear(12.0f, 3 * C);
            k.Bear(2.2f, 0f, BearMood.Sleep);
        }

        /// <summary>The canyon's rock fingers (CPC iPhone): four pillars of different heights, a plank walk between two.</summary>
        static void Pillars(Ctx k)
        {
            float h1 = k.R(1.8f, 2.6f), h2 = k.R(3.2f, 4f), h3 = k.R(2.2f, 2.8f), h4 = k.R(3.4f, 4.2f);
            k.b.Pillar(2.2f, h1).Pillar(4.8f, h2).Pillar(7.8f, h3).Pillar(10.6f, h4).Plank(6.3f, h3, 2.0f);
            k.Bear(2.2f, h1);
            k.Bear(4.8f, h2);
            k.Bear(6.3f, h3, BearMood.Eat);
            k.Bear(7.8f, h3);
            k.Bear(10.6f, h4);
            k.Bear(9.2f, 0f, BearMood.Eat);
            k.Bear(12.2f, 0f, BearMood.Sleep);
        }

        /// <summary>CPC mission 7's low rock roof (the caves): a slab with icicles over the right half, bears under and on it.</summary>
        static void Shelter(Ctx k)
        {
            float top = 3.4f + k.J(0.2f);
            k.b.Ledge(10f, top, 6f, 1f);
            k.Bear(9.6f, 0f, BearMood.Eat, shelter: true);
            if (k.d >= 2f) k.Bear(7.8f, 0f, BearMood.Sleep, shelter: true);
            if (k.d >= 4f) k.Bear(11.6f, 0f, shelter: true);
            k.Bear(8.4f, top);
            k.Bear(10.4f, top, BearMood.Eat);
            if (k.d >= 3f) k.Bear(12.2f, top);
            k.b.Cubes(3.4f, 0f, 3, k.Mat).Wedge(2.6f, 0f, true).Wedge(4.2f, 0f, false);
            k.Bear(3.4f, 3 * C);
            k.Bear(5.6f, 0f, BearMood.Eat);
        }

        /// <summary>A hidden chamber under the left of the arena; the rest is filled with structures.</summary>
        static void Cave(Ctx k)
        {
            k.b.Cave(0.8f, 4.6f, 1.7f, 3.7f);   // a 2.0 gap, wider than the hand-made 1.8: a diving pup fits through
            k.Bear(1.2f, -Deep, BearMood.Eat);
            k.Bear(4.2f, -Deep, BearMood.Sleep);
            foreach (var (a, e) in new[] { (4.6f, 8.4f), (8.8f, 12.4f) })
                k.bears += Structure(k.b, k.rng, a, e, k.helmet, k.stone, 2);
        }

        /// <summary>A button on a plateau in the first lot opens an ice gate in the last; the bears wait behind it.</summary>
        static void GateLevel(Ctx k)
        {
            k.b.Rock(2.7f, 0f, 2.6f, 1.2f).Button(2.7f, 1.2f, 1).Gate(9.2f, 0f, 3, 1);
            k.Bear(10.1f, 0f);
            k.Bear(12.0f, 0f, BearMood.Eat);   // clear of the TNT at 11.05
            if (k.rng.NextDouble() < 0.5) k.b.Tnt(11.05f, 0f);
            k.bears += Structure(k.b, k.rng, 4.6f, 8.4f, k.helmet, k.stone, 2);
        }

        /// <summary>The harbour's plank bridge (CPC mission 10): a walk between two rock posts, bears on it and beside the posts.</summary>
        static void Bridge(Ctx k)
        {
            float h = k.R(2.4f, 3f);
            k.b.Pillar(3.4f, h).Pillar(9.8f, h).Plank(6.6f, h, 5.4f);
            k.Bear(3.4f, h);
            k.Bear(9.8f, h);
            k.Bear(5.0f, h, BearMood.Eat);
            k.Bear(6.4f, h);
            if (k.d >= 2f) k.b.Tnt(7.4f, h);
            else k.Bear(7.9f, h);
            // nothing under the walk: posts, plank and floor close that box, so a bear there could never be reached
            k.Bear(1.6f, 0f, BearMood.Eat);
            k.Bear(11.8f, 0f);
        }

        const float GuardClear = 0.9f;

        /// <summary>More bears as the castles go on: the right-edge perch, then guards on free floor; a TNT crate beside a
        /// bear now and then.</summary>
        static void Extras(Ctx k, Shape shape)
        {
            var b = k.b;
            int target = Mathf.Min(MaxBears, 6 + (int)(k.d * 0.25f));
            bool rightOpen = shape != Shape.Overhang && shape != Shape.Shelter;   // their own ledges fill the right edge
            if (k.d >= 2f && k.bears < target && rightOpen && PerchFree(b)) { b.EdgePerch(3.6f + (float)k.rng.NextDouble(), Roll(k.rng, k.helmet)); k.bears++; }
            foreach (float x in new[] { 12.6f, 1.4f, 6.6f, 9.0f, 3.6f, 11.0f })
            {
                if (k.bears >= target) break;
                if (FloorFree(b, x)) k.Bear(x, 0f, k.rng.NextDouble() < 0.5 ? BearMood.Guard : BearMood.Eat, shelter: Roofed(b, x));
            }
            if (k.d >= 2f && k.rng.NextDouble() < Mathf.Min(0.5f, 0.1f * k.d))
                foreach (float x in new[] { 8.2f, 5.0f, 11.2f, 2.8f })
                    if (FloorFree(b, x) && b.bears.Any(r => Mathf.Abs(r.position.x - x) < 2f)) { b.Tnt(x, 0f); break; }
        }

        /// <summary>Nothing on the floor within reach of x: no rock, block, bear, crate or cave opening.</summary>
        static bool FloorFree(LevelBlueprint b, float x)
        {
            if (x < 1.1f || x > 12.9f) return false;
            if (b.gapTo > b.gapFrom && x > b.gapFrom - 0.6f && x < b.gapTo + 0.6f) return false;
            foreach (var t in b.terrain) if (Mathf.Abs(t.position.x - x) < t.size.x * 0.5f + 0.5f && t.position.y - t.size.y * 0.5f < BearHeight) return false;
            // every plank lies between two posts that close the box under it (review 07/12); the margin may cost a free spot, never a sealed bear
            foreach (var t in b.terrain) if (t.shape == TerrainShape.Plank && Mathf.Abs(t.position.x - x) < t.size.x * 0.5f + 0.5f) return false;
            foreach (var k in b.blocks) if (Mathf.Abs(k.position.x - x) < k.size.x * 0.5f + 0.5f && k.position.y - k.size.y * 0.5f < BearHeight) return false;
            foreach (var r in b.bears) if (Mathf.Abs(r.position.x - x) < GuardClear && Mathf.Abs(r.position.y) < BearHeight) return false;
            foreach (var o in b.objects) if (Mathf.Abs(o.position.x - x) < GuardClear && o.position.y < BearHeight) return false;
            return true;
        }

        /// <summary>A ledge, plank or beam hangs over a floor bear at x: it can only be reached by breaking in or bouncing.</summary>
        static bool Roofed(LevelBlueprint b, float x)
        {
            foreach (var t in b.terrain) if (Mathf.Abs(t.position.x - x) < t.size.x * 0.5f + 0.3f && t.position.y - t.size.y * 0.5f >= BearHeight - 0.01f) return true;
            foreach (var k in b.blocks) if (Mathf.Abs(k.position.x - x) < k.size.x * 0.5f + 0.3f && k.position.y - k.size.y * 0.5f >= BearHeight - 0.01f) return true;
            return false;
        }

        /// <summary>The right-edge perch hangs from x 12.4 at 2.0 and up: nothing of the level may reach in there.</summary>
        static bool PerchFree(LevelBlueprint b) => TopRightOf(b, 12.3f) < 2f;

        static float TopRightOf(LevelBlueprint b, float x)
        {
            float top = 0f;
            foreach (var t in b.terrain) if (t.position.x + t.size.x * 0.5f > x) top = Mathf.Max(top, t.position.y + t.size.y * 0.5f);
            foreach (var k in b.blocks) if (k.position.x + k.size.x * 0.5f > x) top = Mathf.Max(top, k.position.y + k.size.y * 0.5f);
            foreach (var r in b.bears) if (r.position.x + 0.42f > x) top = Mathf.Max(top, r.position.y + BearHeight);
            return top;
        }

        /// <summary>One structure in the lot from <paramref name="a"/> to <paramref name="e"/>; returns the bears it holds.</summary>
        static int Structure(LevelBlueprint b, System.Random rng, float a, float e, float helmet, float stone, int wanted)
        {
            float w = e - a, c = (a + e) * 0.5f;
            int pick = rng.Next(0, 6);
            if (wanted <= 1 && pick == 2) pick = 1;   // an arch holds two
            if (pick == 4 && w < 3.4f) pick = 1;      // a hill needs room for a crest a bear can stand on
            switch (pick)
            {
                case 0:   // a rock pillar with a lookout on top
                {
                    float h = 1.6f + (float)rng.NextDouble() * 1.8f;
                    b.Pillar(c, h).Bear(c, h, helmet: Roll(rng, helmet));
                    if (wanted > 1 && w >= 3f) { b.Bear(c + 1.2f, 0f, mood: BearMood.Eat); return 2; }
                    return 1;
                }
                case 1:   // an ice tower, maybe on a plateau, wedges at its foot
                {
                    float p = rng.Next(0, 3) * 0.6f;
                    int n = rng.Next(2, 5);
                    if (p > 0f) b.Rock(c, 0f, 2.4f, p);
                    for (int i = 0; i < n; i++) b.Box(c, p + i * C, C, C, Roll(rng, stone) ? BlockMaterial.Stone : BlockMaterial.Ice);
                    b.Wedge(c - C, p, true).Wedge(c + C, p, false);
                    b.Bear(c, p + n * C, helmet: Roll(rng, helmet));
                    return 1;
                }
                case 2:   // an arch: two columns under a beam, a bear on top and one sheltered under it
                {
                    float x0 = c - 1.2f;
                    int n = rng.Next(2, 4);
                    b.Cubes(x0, 0f, n).Cubes(x0 + 2.4f, 0f, n).Row(x0, n * C, 4);
                    b.Bear(x0 + 1.2f, (n + 1) * C, helmet: Roll(rng, helmet));
                    b.Bear(x0 + 1.2f, 0f, mood: rng.NextDouble() < 0.5f ? BearMood.Sleep : BearMood.Eat);
                    return 2;
                }
                case 3:   // a plateau with a bear and a short tower
                {
                    float h = 0.8f + rng.Next(0, 2) * 0.4f;
                    int n = rng.Next(1, 3);
                    b.Rock(c, 0f, Mathf.Min(w - 0.4f, 3.2f), h);
                    b.Bear(c - 0.8f, h, mood: BearMood.Eat).Cubes(c + 0.8f, h, n).Bear(c + 0.8f, h + n * C, helmet: Roll(rng, helmet));
                    return 2;
                }
                case 4:   // a hill: ramp up, crest, ramp down, a bear on the crest
                {
                    float h = 1.2f + (float)rng.NextDouble() * 0.8f;
                    b.Ramp(a, 0f, 1.1f, h, true).Rock(c, 0f, w - 2.2f, h).Ramp(e - 1.1f, 0f, 1.1f, h, false);
                    b.Bear(c, h, helmet: Roll(rng, helmet));
                    return 1;
                }
                default:  // guards on the floor, one behind a snow cube
                {
                    b.Cubes(c - 0.9f, 0f, 1, BlockMaterial.Snow).Bear(c - 0.9f, C, mood: BearMood.Eat);
                    if (wanted > 1) { b.Bear(c + 0.7f, 0f, helmet: Roll(rng, helmet)); return 2; }
                    return 1;
                }
            }
        }

        static LevelBlueprint Bonus(System.Random rng, int zone)
        {
            var b = new LevelBlueprint(6).Zone(zone).Kind(LevelKind.Bonus).Rock(6.5f, 0f, 5f, 0.6f);
            int fish = 24 + rng.Next(0, 7);
            float amp = 1.2f + (float)rng.NextDouble() * 1f, phase = (float)rng.NextDouble() * 6.28f, freq = 0.4f + (float)rng.NextDouble() * 0.3f;
            float step = 12.4f / (fish - 1);
            for (int i = 0; i < fish; i++) b.Fish(0.8f + i * step, 3.3f + Mathf.Sin(i * freq + phase) * amp);
            return b;
        }

        /// <summary>A cage or castle boss level. Three layouts take turns along the map (CPC mission 10's rock chamber among
        /// them); in every one the floor left of the boss's perch is open, because a button throws it off to the left
        /// (BossBear.Toppled: -4, 6) and it lands a few units away.</summary>
        static LevelBlueprint Boss(System.Random rng, int zone, float d, bool final, int castle, int slot)
        {
            int guards = (int)(d / 3f);   // guard count grows like before (one step per half castle)
            int lives = Mathf.Clamp(2 + (int)(d / 4f) + (final ? 1 : 0), 2, 5);
            var b = new LevelBlueprint(Mathf.Min(8 + lives - 2, 10)).Zone(zone).Kind(LevelKind.Boss);
            switch ((castle + slot / CageEvery) % 3)
            {
                case 0:   // the first layout: plateau, the boss's pillar, a high rock; the cage hangs in the open
                {
                    float jitter = (float)rng.NextDouble() * 0.6f - 0.3f;
                    b.Rock(2.2f, 0f, 2.6f, 1.2f).Pillar(6.5f + jitter, 3.2f).Rock(10.8f, 0f, 3.4f, 2.0f)
                        .Button(2.2f, 1.2f, 7).Button(10.8f, 2.0f, 7)
                        .Boss(6.5f + jitter, 3.2f, lives, 7).Cage(4.3f, 5.6f)
                        .Bear(11.8f, 2.0f, mood: BearMood.Eat).Bear(1.3f, 1.2f, mood: BearMood.Sleep);
                    if (guards >= 3) b.Bear(9.7f, 2.0f, helmet: true);
                    if (guards >= 5) b.EdgePerch(4.4f, helmet: true);
                    break;
                }
                case 1:   // CPC mission 10: the cage hangs under a rock roof on the left, the boss on a high rock on the right
                {
                    float roof = 5.2f;
                    b.Ledge(1.1f, roof, 5.4f, 0.9f).Cage(2.4f, roof - 0.9f - CageHang)
                        .Button(1.0f, roof, 7).Button(6.6f, 0f, 7)
                        .Rock(10.6f, 0f, 2.4f, 3.2f).Boss(10.0f, 3.2f, lives, 7)
                        .Bear(2.2f, roof, mood: BearMood.Eat).Bear(11.2f, 3.2f).Bear(12.6f, 0f, mood: BearMood.Sleep);
                    if (guards >= 3) b.Bear(3.3f, roof, helmet: true);
                    if (guards >= 5) b.Pillar(8.6f, 1.6f).Bear(8.6f, 1.6f, helmet: true);
                    break;
                }
                default:  // the boss on a plank walk between two posts, guards on the posts (the box under the walk is closed: no bear there)
                {
                    float h = 3f;
                    b.Pillar(4.0f, h).Pillar(9.6f, h).Plank(6.8f, h, 4.6f).Boss(7.6f, h, lives, 7)
                        .Rock(11.8f, 0f, 2.4f, 1.6f).Button(2.6f, 0f, 7).Button(11.2f, 1.6f, 7).Cage(5.6f, 5.9f)
                        .Bear(4.0f, h).Bear(9.6f, h, mood: BearMood.Eat);
                    // nothing on the walk left of the boss: thrown off, it flies over the left post
                    if (guards >= 3) b.Bear(12.5f, 1.6f, helmet: true);   // clear of the button at 11.2
                    if (guards >= 5) b.EdgePerch(4.8f, helmet: true);
                    break;
                }
            }
            return b;
        }

        /// <summary>From a cage's centre to the top of its chain (ArenaObjects.Cage: chain centred 1.6 above, 2.2 long).</summary>
        const float CageHang = 2.7f;

        static bool Roll(System.Random rng, float chance) => rng.NextDouble() < chance;

        const float BearHeight = 1.4f, BumperClear = 1.0f, NearX = 1.0f;

        /// <summary>The highest top (block, rock or bear's head) within <see cref="NearX"/> of x.</summary>
        static float TopNear(LevelBlueprint b, float x)
        {
            float top = 0f;
            foreach (var k in b.blocks) if (Mathf.Abs(k.position.x - x) < k.size.x * 0.5f + NearX) top = Mathf.Max(top, k.position.y + k.size.y * 0.5f);
            foreach (var t in b.terrain) if (Mathf.Abs(t.position.x - x) < t.size.x * 0.5f + NearX) top = Mathf.Max(top, t.position.y + t.size.y * 0.5f);
            foreach (var r in b.bears) if (Mathf.Abs(r.position.x - x) < NearX) top = Mathf.Max(top, r.position.y + BearHeight);
            return top;
        }
    }
}
