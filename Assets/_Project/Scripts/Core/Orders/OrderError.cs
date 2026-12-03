namespace Frontline.Core
{
    public enum OrderError
    {
        None,
        UnknownUnit,
        NotOwnUnit,
        UnitNotActive,
        DuplicateOrder,
        EmptyPath,
        NotAdjacent,
        PathTooLong,
        ArmorPathNotPlains,
        RiverEndsMove,
        StackLimit,
        NotArtillery,
        SupportTargetNotAdjacent,
        NotSupplied,
        InvalidAmount,
        NotEnoughPoints,
    }
}
