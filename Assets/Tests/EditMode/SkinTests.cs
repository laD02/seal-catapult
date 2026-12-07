using System;
using System.Linq;
using NUnit.Framework;
using SealCatapult.Core;
using SealCatapult.Progress;

namespace SealCatapult.Tests
{
    public class SkinTests
    {
        [Test]
        public void EveryKindFitsOneShopPageAndHasOneClassic()
        {
            foreach (SkinKind kind in Enum.GetValues(typeof(SkinKind)))
            {
                var skins = Skins.Of(kind).ToList();
                Assert.That(skins.Count, Is.InRange(2, 9), $"{kind}: the shop grid is 3×3, no scrolling");
                Assert.AreEqual(1, skins.Count(s => s.IsClassic), $"{kind}: one free classic");
                Assert.AreSame(skins[0], Skins.Classic(kind), $"{kind}: the classic is the first card");
            }
            Assert.AreEqual(Skins.KindCount, Enum.GetValues(typeof(SkinKind)).Length);
        }

        [Test]
        public void EverySkinHasANameAndItsPicture()
        {
            foreach (var def in Skins.All)
            {
                Assert.IsTrue(Loc.Has(def.NameKey), $"name of {def.id}");
                if (def.kind == SkinKind.Launcher)
                {
                    // a drawn launcher names a set (base + arm); a repaint uses the classic pictures
                    Assert.IsTrue(Art.Has(Skins.CartBase(def)), $"cart of {def.id}");
                    Assert.IsTrue(Art.Has(Skins.CartArm(def)), $"arm of {def.id}");
                }
                else if (def.kind == SkinKind.Rope)
                    Assert.IsTrue(Art.Has(Skins.RopeSprite(def)), $"rope of {def.id}");
                else if (def.kind == SkinKind.Outfit)
                {
                    // a drawn outfit names its frame set: the frames the shop shows must be there
                    if (def.sprite != null) Assert.IsNotNull(Art.Plain(def.sprite + "_pup_idle_0"), $"standing frame of {def.id}");
                }
                else if (def.sprite != null) Assert.IsTrue(Art.Has(def.sprite), $"sprite {def.sprite} of {def.id}");
            }
            foreach (SkinKind kind in Enum.GetValues(typeof(SkinKind)))
                Assert.IsTrue(Loc.Has("hint_" + kind), $"hint of {kind}");
        }

        [Test]
        public void BuyingSpendsStarsAndPutsTheSkinOn()
        {
            var data = new SaveData { stars = new[] { 3, 3 } };
            var melon = Skins.Find("ball_melon");

            Assert.IsTrue(Skins.TryBuy(data, melon));

            Assert.AreEqual(6 - melon.price, Shop.AvailableStars(data));
            Assert.IsTrue(Skins.Owns(data, melon));
            Assert.AreSame(melon, Skins.Worn(data, SkinKind.Ball));
            Assert.IsFalse(Skins.TryBuy(data, melon), "not sold twice");
        }

        [Test]
        public void TooDearIsRefusedAndNothingChanges()
        {
            var data = new SaveData { stars = new[] { 1 } };
            var dragon = Skins.Find("cart_dragon");

            Assert.IsFalse(Skins.TryBuy(data, dragon));

            Assert.AreEqual(1, Shop.AvailableStars(data));
            Assert.IsFalse(Skins.Owns(data, dragon));
            Assert.IsFalse(Skins.Wear(data, dragon), "an unowned skin cannot be worn");
            Assert.AreSame(Skins.Classic(SkinKind.Launcher), Skins.Worn(data, SkinKind.Launcher));
        }

        [Test]
        public void ASaveFromBeforeFurAndUpgradesWereDroppedIsRefundedAndRefiled()
        {
            // 25/11 save: kinds were Fur, Outfit, ...; 6 stars went on fur_pink (2) + Viking (5)... and 3 on upgrades.
            var data = UnityEngine.JsonUtility.FromJson<SaveData>(
                "{\"stars\":[3,3,3,3],\"spentStars\":10,\"upgrades\":[1,1,0,0,0]," +
                "\"skins\":[\"fur_pink\",\"fit_viking\"],\"worn\":[\"fur_pink\",\"fit_viking\",\"\",\"\",\"\",\"\",\"\"]}");

            data.Normalize();

            CollectionAssert.AreEqual(new[] { "fit_viking" }, data.skins, "the fur colour is gone");
            Assert.AreEqual("fit_viking", Skins.Worn(data, SkinKind.Outfit).id, "still worn, in its new slot");
            Assert.AreEqual(5, data.spentStars, "only what the owned skins cost: the rest comes back");
            Assert.AreEqual(7, Shop.AvailableStars(data));
        }

        [Test]
        public void TheClassicCanBePutBackOn()
        {
            var data = new SaveData { stars = new[] { 3, 3 } };
            Skins.TryBuy(data, Skins.Find("trail_stars"));

            Assert.IsTrue(Skins.Wear(data, Skins.Classic(SkinKind.Trail)));

            Assert.AreSame(Skins.Classic(SkinKind.Trail), Skins.Worn(data, SkinKind.Trail));
            Assert.IsTrue(Skins.Owns(data, Skins.Find("trail_stars")), "still owned");
        }

        [Test]
        public void ABadSaveNeverWearsWhatItDoesNotOwn()
        {
            var data = new SaveData
            {
                stars = new[] { 3 },
                skins = new[] { "ball_melon", "ball_melon", "no_such_skin", null, "ball_classic" },
                worn = new[] { "cart_dragon", "garbage", null },   // not owned, unknown, missing
            };

            data.Normalize();

            CollectionAssert.AreEqual(new[] { "ball_melon" }, data.skins);
            Assert.AreEqual(Skins.KindCount, data.worn.Length);
            foreach (SkinKind kind in Enum.GetValues(typeof(SkinKind)))
                Assert.AreSame(Skins.Classic(kind), Skins.Worn(data, kind), kind.ToString());
            Assert.AreEqual(2, data.spentStars, "what the owned melon cost");
        }

        [Test]
        public void AnOldSaveWithoutSkinFieldsLoadsAsClassic()
        {
            var data = UnityEngine.JsonUtility.FromJson<SaveData>("{\"version\":1,\"stars\":[3,2],\"spentStars\":1}");

            data.Normalize();

            Assert.IsEmpty(data.skins);
            Assert.AreSame(Skins.Classic(SkinKind.Outfit), Skins.Worn(data, SkinKind.Outfit));
            Assert.AreEqual(3, data.stars[0], "progress kept");
        }
    }
}
