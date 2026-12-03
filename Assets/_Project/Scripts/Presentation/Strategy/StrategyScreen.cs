using System;
using Frontline.Core;
using Frontline.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Frontline.Presentation.Strategy
{
    /// <summary>
    /// 임시 전략 화면. Start에서 세션과 화면(UiFactory로 코드 생성)을 만들고 Update에서 시간을 진행한다.
    /// 규칙·진행은 StrategySession에, 작전 명령 입력은 OrderInputController에 있고,
    /// 여기서는 클릭을 그쪽에 넘기고 상태를 그리게만 한다.
    /// AI 대 AI(BothAi)는 볼 수 있게 AiStepSeconds마다 한 단계씩만 진행한다(세션 Tick 자체는 지연 없음).
    /// </summary>
    public sealed class StrategyScreen : MonoBehaviour
    {
        private static readonly Vector2 MapSize = new Vector2(1420f, 1080f);

        [SerializeField] private ScenarioData scenario;

        private Canvas _canvas;
        private MapView _map;
        private HudView _hud;
        private OrderMenuView _menu;
        private ReportView _report;
        private ResultView _result;
        private OrderInputController _input;
        /// <summary>배치 단계에서 옮기려고 고른 부대.</summary>
        private int? _selectedUnit;
        private float _aiTimer;

        /// <summary>메인 메뉴가 다음 판의 설정을 넣는다. 없으면 기본값(무작위 진영, 시간 기반 시드).</summary>
        public static SessionOptions NextOptions { get; set; }

        public StrategySession Session { get; private set; }
        public MapView Map => _map;
        public HudView Hud => _hud;
        public OrderMenuView OrderMenu => _menu;
        public ReportView Report => _report;
        public ResultView ResultPanel => _result;
        public OrderInputController OrderInput => _input;
        /// <summary>AI 대 AI 진행 간격(초). 0이면 프레임마다 한 단계.</summary>
        public float AiStepSeconds { get; set; } = 1f;

        private void Start()
        {
            if (scenario == null)
            {
                Debug.LogError("[Frontline] StrategyScreen has no scenario.");
                return;
            }
            var options = NextOptions ?? new SessionOptions { Seed = SessionOptions.NewSeed() };
            Begin(ScenarioConverter.ToCore(scenario), options);
        }

        private void Update()
        {
            if (Session == null) return;
            if (Session.Options.BothAi)
            {
                _aiTimer += Time.deltaTime;
                if (_aiTimer >= AiStepSeconds)
                {
                    _aiTimer = 0f;
                    Session.Tick(0f);
                }
            }
            else
            {
                Session.Tick(Time.deltaTime);
            }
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
            _aiTimer = 0f;

            Session = new StrategySession(coreScenario, options);
            _input = new OrderInputController(Session);
            BuildUi(coreScenario.Map);
            _menu.Bind(_input, SyncInput);

            Session.Changed += OnChanged;
            Session.TurnResolved += OnTurnResolved;
            Session.Finished += OnFinished;
            _map.RegionClicked += OnRegionClicked;
            _map.UnitClicked += OnUnitClicked;
            _hud.ConfirmDeploymentClicked += OnConfirmClicked;
            _hud.ReadyClicked += OnReadyClicked;
            _hud.SurrenderClicked += OnSurrenderClicked;
            _result.RestartClicked += OnRestartClicked;
            _result.MainMenuClicked += OnMainMenuClicked;

            if (options.BothAi) _hud.SetStatus(Strings.Spectating);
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
            _menu = OrderMenuView.Create(_hud.MenuArea);
            _report = ReportView.Create(_hud.ReportArea);
            _result = ResultView.Create(root);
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
            if (_hud != null)
            {
                _hud.ConfirmDeploymentClicked -= OnConfirmClicked;
                _hud.ReadyClicked -= OnReadyClicked;
                _hud.SurrenderClicked -= OnSurrenderClicked;
            }
            if (_result != null)
            {
                _result.RestartClicked -= OnRestartClicked;
                _result.MainMenuClicked -= OnMainMenuClicked;
            }
        }

        private void OnChanged()
        {
            bool deploying = Session.Phase == MatchPhase.Deployment;
            if (!deploying) _selectedUnit = null;
            RedrawMap();
            _hud.Refresh(Session);
            _menu.Refresh(_input, Session);
            if (Session.Options.BothAi) return;
            if (deploying)
                _hud.SetStatus(Session.UnplacedCount > 0 ? Strings.DeployHint(Session.UnplacedCount) : Strings.AllPlaced);
            else if (Session.Phase == MatchPhase.Orders && Session.LastReport == null && _input.State == InputState.Idle &&
                     string.IsNullOrEmpty(_input.Message))
                _hud.SetStatus(Strings.OrdersHint);
        }

        /// <summary>선택·목표 강조를 지금 단계에 맞게 정하고 지도를 다시 그린다.</summary>
        private void RedrawMap()
        {
            if (Session.Phase == MatchPhase.Deployment)
            {
                _map.SelectedUnit = _selectedUnit;
                _map.TargetRegions = null;
            }
            else
            {
                _map.SelectedUnit = _input.SelectedUnit >= 0 ? _input.SelectedUnit : (int?)null;
                _map.TargetRegions = _input.CandidateRegions;
            }
            _map.Refresh(Session);
        }

        /// <summary>명령 입력 뒤: 지도 강조·명령 메뉴·안내 문구를 입력 상태에 맞춘다.</summary>
        private void SyncInput()
        {
            RedrawMap();
            _menu.Refresh(_input, Session);
            if (!string.IsNullOrEmpty(_input.Message)) _hud.SetStatus(_input.Message);
        }

        private void OnTurnResolved(TurnReport report)
        {
            _input.Reset();
            _report.Show(report, Session.Match.State, Session.PlayerFaction);
            _hud.SetStatus(Strings.TurnSummary(report) + (Session.Phase == MatchPhase.Orders && !Session.Options.BothAi
                ? "\n" + Strings.OrdersHint
                : ""));
        }

        private void OnFinished(MatchResult result)
        {
            _input.Reset();
            _hud.SetStatus(Strings.ResultText(result, Session.PlayerFaction));
            _result.Show(result, Session.PlayerFaction);
        }

        // 단계를 넘기는 버튼은 세션의 보호 시간(단계·턴 변화 뒤 0.5초)이 지나야 먹는다: 더블 클릭 방지.
        private void OnConfirmClicked() => Session.RequestConfirmDeployment();

        private void OnReadyClicked()
        {
            if (!Session.CanAdvanceByInput || Session.Phase != MatchPhase.Orders || Session.Options.BothAi) return;
            _input.Reset();
            Session.RequestReady();
        }

        private void OnSurrenderClicked()
        {
            if (Session.Options.BothAi) return;
            Session.Surrender();
        }

        /// <summary>같은 설정에 새 시드(시간 기반)로 Strategy 씬을 다시 연다.</summary>
        private void OnRestartClicked()
        {
            NextOptions = RetryOptions(Session.Options);
            SceneManager.LoadScene(SceneNames.Strategy);
        }

        /// <summary>다시 하기 설정: 진영·AI 대 AI 여부는 그대로, 시드만 새로(이전 시드와 반드시 다름).</summary>
        public static SessionOptions RetryOptions(SessionOptions previous)
        {
            if (previous == null) throw new ArgumentNullException(nameof(previous));
            ulong seed = SessionOptions.NewSeed();
            if (seed == previous.Seed) seed = unchecked(seed + 1);
            return new SessionOptions { PlayerFaction = previous.PlayerFaction, BothAi = previous.BothAi, Seed = seed };
        }

        private void OnMainMenuClicked() => SceneManager.LoadScene(SceneNames.Boot);

        private void OnUnitClicked(int unitId)
        {
            if (Session.Phase == MatchPhase.Orders)
            {
                _input.ClickUnit(unitId);
                SyncInput();
                return;
            }
            if (Session.Phase != MatchPhase.Deployment) return;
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
            if (Session.Phase == MatchPhase.Orders)
            {
                _input.ClickRegion(region);
                SyncInput();
                return;
            }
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
