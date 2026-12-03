using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Frontline.Core;
using Frontline.Presentation.Strategy;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Frontline.Tests.PlayMode
{
    public class StrategySceneTests
    {
        private static IEnumerator LoadStrategy()
        {
            yield return SceneManager.LoadSceneAsync("Strategy");
            yield return null; // StrategyScreen.Start
        }

        [UnityTest]
        public IEnumerator StrategyScene_DrawsAllRegions()
        {
            yield return LoadStrategy();
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            Assert.That(screen, Is.Not.Null, "Strategy 씬에 StrategyScreen이 없음");
            Assert.That(screen.Session, Is.Not.Null);

            var map = Object.FindAnyObjectByType<MapView>();
            Assert.That(map, Is.Not.Null, "MapView가 만들어지지 않음");
            Assert.That(map.Regions.Count, Is.EqualTo(28));
            Assert.That(map.Regions.Select(r => r.RegionId).Distinct().Count(), Is.EqualTo(28));
        }

        [UnityTest]
        public IEnumerator StrategyScene_ShowsKoreanHud()
        {
            yield return LoadStrategy();
            var hud = Object.FindAnyObjectByType<HudView>();
            Assert.That(hud, Is.Not.Null, "HudView가 만들어지지 않음");

            string text = string.Join("\n", hud.GetComponentsInChildren<TMP_Text>().Select(t => t.text));
            Assert.That(text.Contains("청군") || text.Contains("홍군"), Is.True, "HUD에 진영 이름이 없음: " + text);
            StringAssert.Contains("배치", text);
            StringAssert.Contains("/ 12", text);
        }

        [UnityTest]
        public IEnumerator StrategyScene_PlayerFactionMatchesHud()
        {
            yield return LoadStrategy();
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            var hud = Object.FindAnyObjectByType<HudView>();
            string text = string.Join("\n", hud.GetComponentsInChildren<TMP_Text>().Select(t => t.text));
            StringAssert.Contains(Strings.FactionName(screen.Session.PlayerFaction), text);
        }

        [UnityTest]
        public IEnumerator UnsuppliedUnit_ShowsSupplyWarning()
        {
            yield return LoadStrategy();
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            screen.Begin(TestScenarios.WithIsland(), new SessionOptions { PlayerFaction = Faction.Blue, Seed = 1 });
            yield return null;

            var map = Object.FindAnyObjectByType<MapView>();
            Assert.That(map.Regions.Count, Is.EqualTo(7), "Begin이 새 지도로 다시 그리지 않음");

            screen.Session.Place(0, TestScenarios.Island);
            screen.Session.Place(1, TestScenarios.B1);
            screen.Session.ConfirmDeployment();
            yield return null;

            var cut = map.CardFor(0);
            var ok = map.CardFor(1);
            Assert.That(cut, Is.Not.Null, "보급 끊긴 부대의 카드가 없음");
            Assert.That(ok, Is.Not.Null);
            Assert.That(cut.ShowsSupplyWarning, Is.True);
            Assert.That(ok.ShowsSupplyWarning, Is.False);
            StringAssert.Contains(Strings.SupplyCut, string.Join(" ",
                cut.GetComponentsInChildren<TMP_Text>().Select(t => t.text)));
        }

        [UnityTest]
        public IEnumerator Fog_HidesInvisibleEnemyUnits()
        {
            yield return LoadStrategy();
            var screen = Object.FindAnyObjectByType<StrategyScreen>();
            screen.Begin(TestScenarios.WithIsland(), new SessionOptions { PlayerFaction = Faction.Blue, Seed = 1 });
            screen.Session.ConfirmDeployment();
            yield return null;

            var map = Object.FindAnyObjectByType<MapView>();
            var view = screen.Session.PlayerView;
            var visibleEnemyIds = new HashSet<int>(view.VisibleEnemies.Select(e => e.UnitId));
            var rememberedIds = new HashSet<int>(view.RememberedEnemies.Select(e => e.UnitId));
            foreach (var u in screen.Session.Match.State.Units.Where(u => u.Faction == Faction.Red))
            {
                var card = map.CardFor(u.Id);
                if (visibleEnemyIds.Contains(u.Id) || rememberedIds.Contains(u.Id)) continue;
                Assert.That(card, Is.Null, "보이지 않는 적 부대 " + u.Id + "의 카드가 그려짐");
            }
            foreach (var r in map.Regions)
                Assert.That(r.IsFogged, Is.EqualTo(!view.IsVisible(r.RegionId)), "지역 " + r.RegionId + " 안개 표시");
        }

        [Test]
        public void MapLayout_Korea28_RegionsDoNotCrowdAndStayInside()
        {
            var map = TestScenarios.Default().Map;
            var size = new Vector2(1420f, 1080f);
            var pos = MapView.Layout(map, size);
            Assert.That(pos.Length, Is.EqualTo(28));
            for (int i = 0; i < pos.Length; i++)
            {
                Assert.That(pos[i].x, Is.InRange(0f, size.x), "지역 " + i + " x");
                Assert.That(pos[i].y, Is.InRange(0f, size.y), "지역 " + i + " y");
                for (int j = i + 1; j < pos.Length; j++)
                {
                    var d = pos[j] - pos[i];
                    // 카드(오른쪽 112px)와 원·이름이 겹치지 않을 만큼 떨어져 있다
                    bool apart = Mathf.Abs(d.x) >= 150f || Mathf.Abs(d.y) >= 80f;
                    Assert.That(apart, Is.True, map.Regions[i].Key + "–" + map.Regions[j].Key + " 너무 가까움: " + d);
                }
            }
            // 위도 순서(북쪽이 위)는 크게 뒤집히지 않는다: 평양은 대전보다 위
            Assert.That(pos[map.HqOf(Faction.Red)].y, Is.GreaterThan(pos[map.HqOf(Faction.Blue)].y));
        }

        [Test]
        public void UiSymbols_AreInKoreanFont()
        {
            var font = TMP_Settings.defaultFontAsset;
            string symbols = Strings.UnitSymbol(UnitType.Infantry) + Strings.UnitSymbol(UnitType.Armor) +
                             Strings.UnitSymbol(UnitType.Artillery) + Strings.SupplyCut + Strings.HqMark +
                             Strings.DefendMark + Strings.ReinforceMark + Strings.HoldMark +
                             Strings.EngagementLine("가", "나", true, 1, Strings.RatioText(1.5f), 1) +
                             Strings.BorderPlace("가", "나") + Strings.RatioText(float.PositiveInfinity);
            var missing = symbols.Where(c => c != ' ' && !font.HasCharacter(c, searchFallbacks: true, tryAddCharacter: true));
            Assert.That(missing, Is.Empty, "기본 폰트에 없는 글자 (화면에 □로 나옴)");
        }
    }
}
