namespace NH44.Core
{
    public enum InteractionKind
    {
        Door = 0,
        Gate = 1,
        Vendor = 2,
        Vehicle = 3,
        Container = 4,
        Switch = 5,
        SupernaturalEntrance = 6,
        Pickup = 7,
        Furniture = 8
    }

    public struct InteractionPrompt
    {
        public string EntityId;
        public string ActionLabel;
        public InteractionKind Kind;
        public bool CanInteract;
        public string BlockedReason;
    }

    /// <summary>
    /// Reusable interaction contract with reservation ownership so multiple NPCs
    /// cannot simultaneously occupy the same vendor cart, door, or seat.
    /// </summary>
    public interface IInteractable
    {
        string EntityId { get; }
        InteractionKind Kind { get; }
        bool IsReserved { get; }
        string ReservedByEntityId { get; }

        bool TryReserve(string actorEntityId);
        void ReleaseReservation(string actorEntityId);
        InteractionPrompt GetPrompt(string actorEntityId);
        bool Interact(string actorEntityId);
    }
}
