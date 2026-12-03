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
        public const string OrdersHint = "작전 단계: 시간이 끝나면 턴이 진행됩니다.";
        public const string NotOwnUnitSelected = "자기 부대만 고를 수 있습니다.";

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
            string head = result.Winner == null ? "무승부" : result.Winner == player ? "승리!" : "패배";
            return head + " (" + ReasonText(result.Reason) + ")  청군 " + result.BlueScore.ToString("0") +
                   " : 홍군 " + result.RedScore.ToString("0");
        }

        public static string ReasonText(VictoryReason reason)
        {
            switch (reason)
            {
                case VictoryReason.HqCaptured: return "사령부 점령";
                case VictoryReason.Annihilation: return "적 전멸";
                case VictoryReason.Surrender: return "항복";
                default: return "점수 판정";
            }
        }
    }
}
