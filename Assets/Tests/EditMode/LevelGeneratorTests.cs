using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SealCatapult.Progress;
using UnityEngine;

namespace SealCatapult.Tests
{
    /// <summary>The generated castles (LevelGenerator): stable, playable on paper, and harder castle after castle.</summary>
    public class LevelGeneratorTests
    {
        const int Castles = LevelCatalog.Castles;   // every castle the game has
        const float Eps = 0.02f;

        [Test]
        public void SameLevelEveryTime()
        {
            var a = LevelGenerator.Build(7, 4);
            var b = LevelGenerator.Build(7, 4);
            Assert.AreEqual(a.bears.Count, b.bears.Count);
            Assert.AreEqual(a.puffers, b.puffers);
            for (int i = 0; i < a.bears.Count; i++) Assert.AreEqual(a.bears[i].position, b.bears[i].position);
        }

        [Test]
        public void EveryCastleHasItsCagesBonusesAndFinalBoss()
        {
            for (int c = 0; c < Castles; c++)
            {
                for (int s = c == 0 ? 18 : 0; s < LevelGenerator.PerCastle; s++)   // castle 1's first 18 are hand-made
                {
                    var d = LevelGenerator.Build(c, s);
                    Assert.AreEqual(LevelGenerator.KindForSlot(s), d.kind, $"castle {c + 1} level {s + 1}");
                    if (d.kind == LevelKind.Boss)
                        Assert.IsTrue(d.objects.Any(o => o.kind == ObjectKind.Boss), $"castle {c + 1} level {s + 1}: boss level without a boss");
                }
                Assert.AreEqual((LevelGenerator.PerCastle - 1) / 10 + 1, Enumerable.Range(0, LevelGenerator.PerCastle).Count(s => LevelGenerator.KindForSlot(s) == LevelKind.Boss), "a boss every tenth level, the last one the castle's");
                Assert.AreEqual(LevelKind.Boss, LevelGenerator.KindForSlot(LevelGenerator.FinalSlot));
            }
        }

        [Test]
        public void EveryNormalLevelCanBePassed()
        {
            for (int c = 0; c < Castles; c++)
                for (int s = c == 0 ? 18 : 0; s < LevelGenerator.PerCastle; s++)
                {
                    if (LevelGenerator.KindForSlot(s) != LevelKind.Normal) continue;
                    var d = LevelGenerator.Build(c, s);
                    string where = $"castle {c + 1} level {s + 1}";
                    Assert.Greater(d.bears.Count, 0, where);
                    Assert.That(d.requiredBears, Is.InRange(1, d.bears.Count), where);
                    Assert.GreaterOrEqual(d.puffers, d.requiredBears, $"{where}: fewer pups than bears to knock out");
                    foreach (var bear in d.bears)
                    {
                        var p = bear.position;
                        Assert.That(p.x, Is.InRange(0.6f, 13.8f), $"{where}: bear outside the arena at {p}");
                        Assert.IsFalse(Inside(d, p), $"{where}: bear buried in a block or rock at {p}");
                        Assert.IsTrue(Supported(d, p), $"{where}: bear floating at {p}");
                    }
                    foreach (var o in d.objects.Where(o => o.kind == ObjectKind.Bumper || o.kind == ObjectKind.Tnt))
                    {
                        Assert.IsFalse(Inside(d, o.position), $"{where}: {o.kind} buried at {o.position}");
                        foreach (var bear in d.bears)
                            Assert.IsFalse(Mathf.Abs(o.position.x - bear.position.x) < 0.82f && o.position.y > bear.position.y - 0.5f && o.position.y < bear.position.y + 1.4f,
                                $"{where}: {o.kind} at {o.position} touches the bear at {bear.position}");
                    }
                    for (int i = 0; i < d.bears.Count; i++)
                        for (int j = i + 1; j < d.bears.Count; j++)
                        {
                            var a = d.bears[i].position; var b = d.bears[j].position;
                            Assert.IsFalse(Mathf.Abs(a.y - b.y) < 0.5f && Mathf.Abs(a.x - b.x) < 0.85f, $"{where}: bears overlap at {a} and {b}");
                        }
                }
        }

        /// <summary>Nothing of a level stands inside anything else: bear bodies clear of rock and ice, blocks clear of rock
        /// and of each other (ramps are triangles, so only their own pieces are skipped).</summary>
        [Test]
        public void NothingOverlaps()
        {
            for (int c = 0; c < Castles; c++)
                for (int s = c == 0 ? 18 : 0; s < LevelGenerator.PerCastle; s++)
                {
                    if (LevelGenerator.KindForSlot(s) == LevelKind.Bonus) continue;
                    var d = LevelGenerator.Build(c, s);
                    string where = $"castle {c + 1} level {s + 1} ({(d.kind == LevelKind.Boss ? "boss" : LevelGenerator.ShapeFor(c, s).ToString())})";
                    foreach (var bear in d.bears) Assert.IsTrue(Supported(d, bear.position), $"{where}: bear floating at {bear.position}");
                    foreach (var o in d.objects.Where(o => o.kind == ObjectKind.Boss || o.kind == ObjectKind.Button))
                        Assert.IsTrue(Supported(d, o.position), $"{where}: {o.kind} floating at {o.position}");
                    var solid = d.terrain.Where(t => t.shape != TerrainShape.RampUpLeft && t.shape != TerrainShape.RampUpRight)
                        .Select(t => new Rect(t.position - t.size * 0.5f, t.size)).ToList();
                    var blocks = d.blocks.Select(b => new Rect(b.position - b.size * 0.5f, b.size)).ToList();
                    foreach (var bear in d.bears)
                    {
                        var body = new Rect(bear.position.x - 0.4f, bear.position.y + Eps, 0.8f, 1.38f);
                        foreach (var r in solid.Concat(blocks)) Assert.IsFalse(body.Overlaps(Shrink(r)), $"{where}: bear at {bear.position} inside {r}");
                    }
                    for (int i = 0; i < blocks.Count; i++)
                    {
                        foreach (var r in solid) Assert.IsFalse(Shrink(blocks[i]).Overlaps(Shrink(r)), $"{where}: block {blocks[i]} inside rock {r}");
                        for (int j = i + 1; j < blocks.Count; j++) Assert.IsFalse(Shrink(blocks[i]).Overlaps(Shrink(blocks[j])), $"{where}: blocks {blocks[i]} and {blocks[j]} overlap");
                    }
                }
        }

        /// <summary>Review 07/12: a bear boxed in by rock (posts, a plank and the floor) can never be hit, so the level can never
        /// be Perfect. Floods open air from the sky through unbreakable terrain (ice is breakable, ramps are left open) with a
        /// pup-sized probe; every bear must be touched by it.</summary>
        [Test]
        public void EveryBearCanBeReached()
        {
            for (int c = 0; c < Castles; c++)
                for (int s = c == 0 ? 18 : 0; s < LevelGenerator.PerCastle; s++)
                {
                    if (LevelGenerator.KindForSlot(s) == LevelKind.Bonus) continue;
                    var d = LevelGenerator.Build(c, s);
                    var open = OpenAir(d);
                    foreach (var bear in d.bears)
                    {
                        bool hit = false;
                        for (float x = bear.position.x - 0.4f; x <= bear.position.x + 0.4f && !hit; x += Cell)
                            for (float y = bear.position.y; y <= bear.position.y + 1.4f && !hit; y += Cell)
                                hit = open.Contains(CellOf(x, y));
                        Assert.IsTrue(hit, $"castle {c + 1} level {s + 1}: bear at {bear.position} is sealed in");
                    }
                }
        }

        const float Cell = 0.25f, Probe = 0.25f, SkyY = 9.8f, CaveFloor = -SealCatapult.Attack.AttackPhase.CaveDepth, CaveRoof = -0.8f, RightEdge = 14.5f;   // CaveRoof: AttackPhase.CaveRoof; RightEdge: past the edge perch

        static (int, int) CellOf(float x, float y) => (Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(y / Cell));

        static HashSet<(int, int)> OpenAir(LevelBlueprint d)
        {
            var rock = d.terrain.Where(t => t.shape != TerrainShape.RampUpLeft && t.shape != TerrainShape.RampUpRight)
                .Select(t => new Rect(t.position - t.size * 0.5f, t.size)).ToList();
            bool cave = d.caveTo > d.caveFrom && d.gapTo > d.gapFrom;
            bool Solid(float x, float y)
            {
                if (x < 0.6f || x > RightEdge || y > SkyY + 0.5f) return true;
                if (y < 0f && !(cave && y > CaveFloor && x > d.caveFrom && x < d.caveTo && (y < CaveRoof || (x > d.gapFrom && x < d.gapTo)))) return true;
                return rock.Any(r => r.Overlaps(new Rect(x - Probe, y - Probe, 2 * Probe, 2 * Probe)));
            }
            var seen = new HashSet<(int, int)>();
            var todo = new Queue<(int, int)>();
            for (float x = 0.75f; x < RightEdge; x += Cell) { var a = CellOf(x, SkyY); if (seen.Add(a)) todo.Enqueue(a); }
            while (todo.Count > 0)
            {
                var (i, j) = todo.Dequeue();
                foreach (var n in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) })
                    if (!seen.Contains(n) && !Solid((n.Item1 + 0.5f) * Cell, (n.Item2 + 0.5f) * Cell)) { seen.Add(n); todo.Enqueue(n); }
            }
            return seen;
        }

        /// <summary>The map reads like CPC's: each castle plays many shapes, and two neighbouring stones never share one.</summary>
        [Test]
        public void MapStonesGetVariedShapes()
        {
            for (int c = 0; c < Castles; c++)
            {
                var normal = Enumerable.Range(0, LevelGenerator.PerCastle).Where(s => LevelGenerator.KindForSlot(s) == LevelKind.Normal).ToList();
                Assert.GreaterOrEqual(normal.Select(s => LevelGenerator.ShapeFor(c, s)).Distinct().Count(), 7, $"castle {c + 1}");
                foreach (int s in normal)
                    if (normal.Contains(s + 1))
                        Assert.AreNotEqual(LevelGenerator.ShapeFor(c, s), LevelGenerator.ShapeFor(c, s + 1), $"castle {c + 1} levels {s + 1} and {s + 2}");
            }
        }

        static Rect Shrink(Rect r) => Rect.MinMaxRect(r.xMin + Eps, r.yMin + Eps, r.xMax - Eps, r.yMax - Eps);

        [Test]
        public void LaterCastlesAreHarder()
        {
            Assert.Greater(Average(6, d => d.bears.Count), Average(1, d => d.bears.Count), "more bears later");
            Assert.Less(Average(6, d => d.puffers - d.requiredBears), Average(1, d => d.puffers - d.requiredBears), "fewer spare pups later");
        }

        static float Average(int castle, System.Func<LevelBlueprint, float> f) =>
            Enumerable.Range(0, LevelGenerator.PerCastle).Where(s => LevelGenerator.KindForSlot(s) == LevelKind.Normal).Average(s => f(LevelGenerator.Build(castle, s)));

        static bool Inside(LevelBlueprint d, Vector2 p)
        {
            foreach (var b in d.blocks)
                if (Mathf.Abs(p.x - b.position.x) < b.size.x * 0.5f - Eps && p.y > b.position.y - b.size.y * 0.5f + Eps && p.y < b.position.y + b.size.y * 0.5f - Eps) return true;
            foreach (var t in d.terrain)
                if (Mathf.Abs(p.x - t.position.x) < t.size.x * 0.5f - Eps && p.y > t.position.y - t.size.y * 0.5f + Eps && p.y < t.position.y + t.size.y * 0.5f - Eps) return true;
            return false;
        }

        /// <summary>Feet on the floor, in the cave, or on top of a block or rock under them.</summary>
        static bool Supported(LevelBlueprint d, Vector2 p)
        {
            if (Mathf.Abs(p.y) < Eps) return true;
            if (p.y < 0f) return d.caveTo > d.caveFrom && p.x > d.caveFrom && p.x < d.caveTo;
            foreach (var b in d.blocks)
                if (Mathf.Abs(p.x - b.position.x) < b.size.x * 0.5f + Eps && Mathf.Abs(p.y - (b.position.y + b.size.y * 0.5f)) < Eps) return true;
            foreach (var t in d.terrain)
                if (Mathf.Abs(p.x - t.position.x) < t.size.x * 0.5f + Eps && Mathf.Abs(p.y - (t.position.y + t.size.y * 0.5f)) < Eps) return true;
            return false;
        }
    }
}
