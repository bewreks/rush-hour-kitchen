namespace RHK.Input
{
    public readonly struct InputContext
    {
        public bool PointerOverUI { get; }
        public bool ModalOpen { get; }
        public bool StationDragActive { get; }
        public bool PointerOverKitchen { get; }
        public InputContext(bool pointerOverUI, bool modalOpen, bool stationDragActive, bool pointerOverKitchen)
        {
            PointerOverUI = pointerOverUI; ModalOpen = modalOpen;
            StationDragActive = stationDragActive; PointerOverKitchen = pointerOverKitchen;
        }
    }

    public static class InputRoutingPolicy
    {
        public static bool CanCameraNavigate(InputContext context) => context.PointerOverKitchen &&
            !context.PointerOverUI && !context.ModalOpen && !context.StationDragActive;
    }
}
