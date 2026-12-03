namespace Frontline.Core
{
    public readonly struct OrderValidation
    {
        public OrderValidation(int unitId, OrderError error) { UnitId = unitId; Error = error; }
        public int UnitId { get; }
        public OrderError Error { get; }
        public bool IsValid => Error == OrderError.None;
    }
}
