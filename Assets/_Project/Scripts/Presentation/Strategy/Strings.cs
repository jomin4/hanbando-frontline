using System.Globalization;
using Frontline.Core;

namespace Frontline.Presentation.Strategy
{
    /// <summary>전략 화면의 한국어 문구 모음.</summary>
    public static class Strings
    {
        public const string GameTitle = "한반도 전선";
        public const string ConfirmDeployment = "배치 완료";
        public const string SupplyCut = "⚠ 보급 끊김";
        public const string HqMark = "★";
        public const string Seconds = "초";
        public const string NoTime = "-";
        public const string RememberedMark = "?";

        public const string FactionLabel = "진영";
        public const string TurnLabel = "턴";
        public const string PhaseLabel = "단계";
        public const string TimeLabel = "남은 시간";
        public const string PointsLabel = "보충 포인트";

        public const string AllPlaced = "모든 부대를 놓았습니다. [배치 완료]를 누르세요. 시간이 끝나면 자동으로 확정됩니다.";
        public const string OrdersHint = "작전 단계: 자기 부대 카드를 누르고 명령을 고른 뒤 지역을 누르세요." +
                                         " [준비 완료]를 누르거나 시간이 끝나면 턴이 진행됩니다.";
        public const string NotOwnUnitSelected = "자기 부대만 고를 수 있습니다.";

        // 메인 메뉴
        public const string AiMatch = "AI 대전";
        public const string Quit = "종료";

        // HUD 버튼
        public const string Ready = "준비 완료";
        public const string Surrender = "항복";
        public const string SurrenderConfirm = "한 번 더 누르면 항복";
        public const string Spectating = "AI 대 AI 관전 중입니다.";

        // 명령 메뉴
        public const string OrderMenuTitle = "명령";
        public const string NoUnitSelected = "부대를 고르지 않았습니다.";
        public const string Move = "이동";
        public const string Defend = "방어";
        public const string Reinforce = "보충";
        public const string Support = "포격 지원";
        public const string Hold = "대기";
        public const string ConfirmMove = "이동 확정";
        public const string Cancel = "취소";
        public const string ClearOrder = "명령 해제";
        /// <summary>방어 명령을 받은 부대 카드에 붙는 방패(진지) 표시. Noto Sans KR에 있는 글자만 쓴다(◈·🛡 없음).</summary>
        public const string DefendMark = "▣";
        public const string ReinforceMark = "+";
        public const string HoldMark = "…";

        public const string SelectUnitFirst = "먼저 자기 부대 카드를 누르세요.";
        public const string ChooseSecondStep = "한 칸 더 갈 평지를 누르거나 [이동 확정]을 누르세요.";
        public const string ChooseSupportTarget = "포격 지원할 옆 지역을 누르세요.";
        public const string AlreadyFull = "이미 최대 전력입니다.";
        public const string OrderCleared = "명령을 해제했습니다. 이 부대는 대기합니다.";

        // 결과 화면
        public const string Win = "승리";
        public const string Lose = "패배";
        public const string Draw = "무승부";
        public const string Restart = "다시 하기";
        public const string MainMenu = "메인 메뉴";

        // 턴 보고서
        public const string ReportTitle = "턴 결과";
        public const string ReportEmpty = "아직 해석한 턴이 없습니다.";
        public const string NothingHappened = "교전·점령 없음";

        public static string FactionName(Faction f) => f == Faction.Blue ? "청군" : "홍군";

        public static string PhaseName(MatchPhase p)
        {
            switch (p)
            {
                case MatchPhase.Deployment: return "배치";
                case MatchPhase.Orders: return "작전";
                default: return "종료";
            }
        }

        public static string UnitTypeName(UnitType t)
        {
            switch (t)
            {
                case UnitType.Infantry: return "보병";
                case UnitType.Armor: return "기갑";
                default: return "포병";
            }
        }

        /// <summary>병과 기호(NATO 기호에서 딴 글자). Noto Sans KR에 있는 글자만 쓴다.</summary>
        public static string UnitSymbol(UnitType t)
        {
            switch (t)
            {
                case UnitType.Infantry: return "×";
                case UnitType.Armor: return "◆";
                default: return "●";
            }
        }

        public static string BandName(StrengthBand b)
        {
            switch (b)
            {
                case StrengthBand.Strong: return "강";
                case StrengthBand.Medium: return "중";
                default: return "약";
            }
        }

        /// <summary>턴 표시 "3 / 12".</summary>
        public static string TurnOf(int turn, int maxTurns) => turn + " / " + maxTurns;

        public static string TimeOf(float secondsLeft)
            => secondsLeft <= 0f ? NoTime : UnityEngine.Mathf.CeilToInt(secondsLeft) + Seconds;

        public static string DeployHint(int unplaced)
            => "배치 단계: 미배치 부대 " + unplaced + "개. 자기 지역을 누르면 다음 부대를 놓습니다" +
               " (부대 카드를 먼저 누르면 그 부대를 옮깁니다).";

        public static string SelectRegionFor(UnitType t) => UnitTypeName(t) + " 부대를 놓을 자기 지역을 누르세요.";

        public static string DeploymentErrorText(DeploymentError e)
        {
            switch (e)
            {
                case DeploymentError.RegionNotOwned: return "자기 진영 지역에만 배치할 수 있습니다.";
                case DeploymentError.StackLimit: return "한 지역에 놓을 수 있는 부대 수를 넘었습니다.";
                case DeploymentError.NotOwnUnit: return NotOwnUnitSelected;
                case DeploymentError.UnknownRegion: return "없는 지역입니다.";
                default: return "배치할 수 없는 부대입니다.";
            }
        }

        /// <summary>턴 결과 한 줄 요약(자세한 보고서는 별도 패널).</summary>
        public static string TurnSummary(TurnReport r)
            => r.Turn + "턴 결과: 이동 " + r.Moves.Count + "건, 교전 " + r.Engagements.Count + "건, 점령 " +
               r.Cleanup.Captures.Count + "건.";

        public static string ResultText(MatchResult result, Faction player)
        {
            if (result == null) return "";
            return ResultTitle(result, player) + " (" + ResultReason(result, player) + ")  " + ScoreLine(result);
        }

        /// <summary>"승리" / "패배" / "무승부" (플레이어 기준).</summary>
        public static string ResultTitle(MatchResult result, Faction player)
            => result.Winner == null ? Draw : result.Winner == player ? Win : Lose;

        /// <summary>결과 이유. 점수 판정이면 "점수 13.0 : 12.6"(플레이어 : 상대).</summary>
        public static string ResultReason(MatchResult result, Faction player)
        {
            if (result.Reason != VictoryReason.Score) return ReasonText(result.Reason);
            float mine = player == Faction.Blue ? result.BlueScore : result.RedScore;
            float theirs = player == Faction.Blue ? result.RedScore : result.BlueScore;
            return "점수 " + Score(mine) + " : " + Score(theirs);
        }

        /// <summary>"청군 13.0 : 홍군 12.6".</summary>
        public static string ScoreLine(MatchResult result)
            => FactionName(Faction.Blue) + " " + Score(result.BlueScore) + " : " + FactionName(Faction.Red) + " " +
               Score(result.RedScore);

        public static string ReasonText(VictoryReason reason)
        {
            switch (reason)
            {
                case VictoryReason.HqCaptured: return "사령부 점령";
                case VictoryReason.Annihilation: return "전멸";
                case VictoryReason.Surrender: return "항복";
                default: return "점수 판정";
            }
        }

        private static string Score(float score) => score.ToString("0.0", CultureInfo.InvariantCulture);

        /// <summary>이긴 쪽 시점의 전투력 비(RatioText(ratio, true)).</summary>
        public static string RatioText(float ratio) => RatioText(ratio, true);

        /// <summary>
        /// 플레이어 쪽을 먼저 쓰는 전투력 비. ratio는 BattleOutcome.Ratio(이긴 쪽 ÷ 진 쪽, ≥1).
        /// 이겼으면 "전력비 1.8 : 1", 졌으면 "전력비 1 : 1.8".
        /// 진 쪽 전투력이 0이면 Ratio가 무한대이므로 "∞" 대신 이겼으면 "전력비 압도", 졌으면 "적 전력 압도".
        /// </summary>
        public static string RatioText(float ratio, bool playerWon)
        {
            if (float.IsNaN(ratio) || float.IsInfinity(ratio) || ratio >= 100f)
                return playerWon ? "전력비 압도" : "적 전력 압도";
            string x = ratio.ToString("0.0", CultureInfo.InvariantCulture);
            return playerWon ? "전력비 " + x + " : 1" : "전력비 1 : " + x;
        }

        // ---- 명령 입력 ----

        public static string OrderName(Order order)
        {
            switch (order)
            {
                case MoveOrder _: return Move;
                case DefendOrder _: return Defend;
                case ReinforceOrder r: return Reinforce + " " + ReinforceMark + r.Amount;
                case ArtillerySupportOrder _: return Support;
                default: return Hold;
            }
        }

        public static string UnitSelected(UnitState unit, Order pending)
            => UnitTypeName(unit.Type) + " 부대(전력 " + unit.Strength + "): 명령을 고르세요." +
               (pending != null ? " 현재 명령: " + OrderName(pending) + "." : "");

        public static string ChooseMoveTarget(UnitType t)
            => t == UnitType.Armor
                ? "이동할 옆 지역을 누르세요. 기갑은 평지로 한 칸 더 갈 수 있습니다."
                : "이동할 옆 지역을 누르세요.";

        public static string OrderAccepted(UnitType t, Order order)
            => UnitTypeName(t) + " 부대에 " + OrderName(order) + " 명령을 내렸습니다.";

        // ---- 턴 보고서 ----

        public static string ReportHeader(int turn) => turn + "턴 결과";

        public static string ReportMoves(int own, int enemySeen)
            => "이동: 아군 " + own + "개 부대" + (enemySeen > 0 ? ", 적 이동 목격 " + enemySeen + "건" : "");

        public static string EngagementKindName(EngagementKind kind, bool playerDefends)
        {
            switch (kind)
            {
                case EngagementKind.BorderMeeting: return "조우전";
                case EngagementKind.SimultaneousEntry: return "동시 진입";
                default: return playerDefends ? "방어" : "공격";
            }
        }

        /// <summary>"서울에서 공격 — 승리, 손실 12 (전력비 1.8 : 1, 부대 1개 소멸)".</summary>
        public static string EngagementLine(string place, string kind, bool won, int loss, string ratio, int destroyed)
            => place + "에서 " + kind + " — " + (won ? Win : Lose) + ", 손실 " + loss + " (" + ratio +
               (destroyed > 0 ? ", 아군 부대 " + destroyed + "개 소멸" : "") + ")";

        public static string BorderPlace(string a, string b) => a + "–" + b + " 사이";

        public static string CaptureLine(string region, bool gained) => (gained ? "점령: " : "상실: ") + region;

        public static string ReinforceLine(UnitType t, int amount) => "보충: " + UnitTypeName(t) + " " + ReinforceMark + amount;

        public static string AttritionLine(int units, int destroyed)
            => "보급 끊김 소모: 부대 " + units + "개" + (destroyed > 0 ? " (" + destroyed + "개 소멸)" : "");

        public static string PointsGained(int points) => "보충 포인트 " + ReinforceMark + points;
    }
}
