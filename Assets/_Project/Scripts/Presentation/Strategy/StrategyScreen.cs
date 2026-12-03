using System;
using Frontline.Core;
using Frontline.Data;
using UnityEngine;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 임시 전략 화면. Start에서 세션과 화면(UiFactory로 코드 생성)을 만들고 Update에서 시간을 진행한다.
    /// 규칙·진행은 StrategySession에 있고, 여기서는 입력을 세션에 넘기고 상태를 그리게만 한다.
    /// </summary>
    public sealed class StrategyScreen : MonoBehaviour
    {
        private static readonly Vector2 MapSize = new Vector2(1420f, 1080f);

        [SerializeField] private ScenarioData scenario;

        private Canvas _canvas;
        private MapView _map;
        private HudView _hud;
        private int? _selectedUnit;

        /// <summary>메인 메뉴가 다음 판의 설정을 넣는다. 없으면 기본값(무작위 진영, 시간 기반 시드).</summary>
        public static SessionOptions NextOptions { get; set; }

        public StrategySession Session { get; private set; }
        public MapView Map => _map;
        public HudView Hud => _hud;

        private void Start()
        {
            if (scenario == null)
            {
                Debug.LogError("[Frontline] StrategyScreen has no scenario.");
                return;
            }
            var options = NextOptions ?? new SessionOptions { Seed = (ulong)DateTime.UtcNow.Ticks };
            Begin(ScenarioConverter.ToCore(scenario), options);
        }

        private void Update()
        {
            if (Session == null) return;
            Session.Tick(Time.deltaTime);
            _hud.Refresh(Session); // 남은 시간은 매 프레임 바뀐다
        }

        private void OnDestroy() => Unsubscribe();

        /// <summary>새 세션을 시작하고 화면을 그 지도로 다시 만든다.</summary>
        public void Begin(Scenario coreScenario, SessionOptions options)
        {
            Unsubscribe();
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
                Destroy(_canvas.gameObject);
            }
            _selectedUnit = null;

            Session = new StrategySession(coreScenario, options);
            BuildUi(coreScenario.Map);

            Session.Changed += OnChanged;
            Session.TurnResolved += OnTurnResolved;
            Session.Finished += OnFinished;
            _map.RegionClicked += OnRegionClicked;
            _map.UnitClicked += OnUnitClicked;
            _hud.ConfirmDeploymentClicked += OnConfirmClicked;

            OnChanged();
        }

        private void BuildUi(MapDef map)
        {
            var camera = Camera.main;
            if (camera != null) camera.backgroundColor = UiFactory.Background;
            _canvas = UiFactory.CreateCanvas("StrategyCanvas", transform, camera);
            var root = (RectTransform)_canvas.transform;

            var mapRoot = UiFactory.CreateRect("Map", root);
            mapRoot.anchorMin = new Vector2(0f, 0.5f);
            mapRoot.anchorMax = new Vector2(0f, 0.5f);
            mapRoot.pivot = new Vector2(0f, 0.5f);
            mapRoot.sizeDelta = MapSize;
            mapRoot.anchoredPosition = Vector2.zero;
            _map = MapView.Create(mapRoot, map);

            var hudRoot = UiFactory.CreateRect("Hud", root);
            hudRoot.anchorMin = new Vector2(1f, 0f);
            hudRoot.anchorMax = new Vector2(1f, 1f);
            hudRoot.pivot = new Vector2(1f, 0.5f);
            hudRoot.sizeDelta = new Vector2(UiFactory.ReferenceResolution.x - MapSize.x, 0f);
            hudRoot.anchoredPosition = Vector2.zero;
            _hud = HudView.Create(hudRoot);
        }

        private void Unsubscribe()
        {
            if (Session != null)
            {
                Session.Changed -= OnChanged;
                Session.TurnResolved -= OnTurnResolved;
                Session.Finished -= OnFinished;
            }
            if (_map != null)
            {
                _map.RegionClicked -= OnRegionClicked;
                _map.UnitClicked -= OnUnitClicked;
            }
            if (_hud != null) _hud.ConfirmDeploymentClicked -= OnConfirmClicked;
        }

        private void OnChanged()
        {
            if (Session.Phase != MatchPhase.Deployment) _selectedUnit = null;
            _map.SelectedUnit = _selectedUnit;
            _map.Refresh(Session);
            _hud.Refresh(Session);
            if (Session.Phase == MatchPhase.Deployment)
                _hud.SetStatus(Session.UnplacedCount > 0 ? Strings.DeployHint(Session.UnplacedCount) : Strings.AllPlaced);
            else if (Session.Phase == MatchPhase.Orders && Session.LastReport == null)
                _hud.SetStatus(Strings.OrdersHint);
        }

        private void OnTurnResolved(TurnReport report) => _hud.SetStatus(Strings.TurnSummary(report));

        private void OnFinished(MatchResult result) => _hud.SetStatus(Strings.ResultText(result, Session.PlayerFaction));

        private void OnConfirmClicked()
        {
            if (Session.Phase == MatchPhase.Deployment) Session.ConfirmDeployment();
        }

        private void OnUnitClicked(int unitId)
        {
            if (Session.Phase != MatchPhase.Deployment) return; // 작전 명령 입력은 다음 단계(Task 14)
            if (Session.Match.State.Unit(unitId).Faction != Session.PlayerFaction)
            {
                _hud.SetStatus(Strings.NotOwnUnitSelected);
                return;
            }
            _selectedUnit = _selectedUnit == unitId ? (int?)null : unitId;
            _map.SelectedUnit = _selectedUnit;
            _map.Refresh(Session);
            _hud.SetStatus(_selectedUnit != null
                ? Strings.SelectRegionFor(Session.Match.State.Unit(unitId).Type)
                : Strings.DeployHint(Session.UnplacedCount));
        }

        private void OnRegionClicked(int region)
        {
            if (Session.Phase != MatchPhase.Deployment) return;
            int? unit = _selectedUnit ?? Session.NextUnplacedUnit();
            if (unit == null)
            {
                _hud.SetStatus(Strings.AllPlaced);
                return;
            }
            _selectedUnit = null;
            var issues = Session.Place(unit.Value, region); // 성공하면 Changed → 다시 그림
            if (issues.Count > 0)
            {
                _map.SelectedUnit = null;
                _map.Refresh(Session);
                _hud.SetStatus(Strings.DeploymentErrorText(issues[0].Error));
            }
        }
    }
}
