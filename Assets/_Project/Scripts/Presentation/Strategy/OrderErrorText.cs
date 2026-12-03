using Frontline.Core;

namespace Frontline.Presentation.Strategy
{
    /// <summary>명령 검사 오류(OrderError)의 한국어 문구. 규칙 수치는 RulesConfig에서 읽는다.</summary>
    public static class OrderErrorText
    {
        /// <summary>기본 규칙(RulesConfig.Default) 수치로 만든 문구.</summary>
        public static string Korean(OrderError e) => Korean(e, null);

        /// <summary>rules가 null이면 RulesConfig.Default()의 수치를 쓴다. None은 빈 문자열.</summary>
        public static string Korean(OrderError e, RulesConfig rules)
        {
            switch (e)
            {
                case OrderError.None: return "";
                case OrderError.UnknownUnit: return "없는 부대입니다";
                case OrderError.NotOwnUnit: return "자기 부대에만 명령할 수 있습니다";
                case OrderError.UnitNotActive: return "지도 위에 살아 있는 부대에만 명령할 수 있습니다";
                case OrderError.DuplicateOrder: return "한 부대에는 명령을 하나만 내릴 수 있습니다";
                case OrderError.EmptyPath: return "이동할 지역을 고르세요";
                case OrderError.NotAdjacent: return "길로 이어진 옆 지역으로만 이동할 수 있습니다";
                case OrderError.PathTooLong:
                    return "보병·포병은 한 칸, 기갑은 평지로 " + R(rules).ArmorPlainsMoveRange + "칸까지만 이동할 수 있습니다";
                case OrderError.ArmorPathNotPlains: return "기갑은 평지로만 두 칸 이상 이동할 수 있습니다";
                case OrderError.RiverEndsMove: return "강을 건너면 그 지역에서 멈춥니다";
                case OrderError.StackLimit:
                    return "한 지역에는 아군 부대를 " + R(rules).StackLimit + "개까지만 둘 수 있습니다";
                case OrderError.NotArtillery: return "포격 지원은 포병만 할 수 있습니다";
                case OrderError.SupportTargetNotAdjacent: return "포격 지원은 옆 지역에만 할 수 있습니다";
                case OrderError.NotSupplied: return "보급이 끊긴 부대는 보충할 수 없습니다";
                case OrderError.InvalidAmount:
                    return "보충은 한 번에 1~" + R(rules).ReinforceMaxPerOrder + "만큼만 할 수 있습니다";
                case OrderError.NotEnoughPoints: return "보충 포인트가 부족합니다";
                default: return "그 명령은 내릴 수 없습니다";
            }
        }

        private static RulesConfig R(RulesConfig rules) => rules ?? RulesConfig.Default();
    }
}
