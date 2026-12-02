using System;
using RHK.Application.Contracts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RHK.Input
{
    /// <summary>Single game input reader. UI Toolkit owns its own native UI events.</summary>
    public sealed class HarnessInputRouter : IDisposable
    {
        private readonly IInputGate gate;
        private readonly IHarnessSession session;
        private readonly ICameraNavigation camera;
        private readonly InputActionMap map;
        private readonly InputAction pointer, pan, delta, zoom, pause;
        private bool disposed, panCaptured;

        public HarnessInputRouter(IInputGate gate, IHarnessSession session, ICameraNavigation camera)
        {
            this.gate = gate; this.session = session; this.camera = camera;
            map = new InputActionMap("KitchenHarness");
            pointer = map.AddAction("Pointer", InputActionType.PassThrough, "<Pointer>/position");
            pan = map.AddAction("Pan", InputActionType.Button, "<Mouse>/rightButton");
            delta = map.AddAction("Delta", InputActionType.PassThrough, "<Pointer>/delta");
            zoom = map.AddAction("Zoom", InputActionType.PassThrough, "<Mouse>/scroll/y");
            pause = map.AddAction("Pause", InputActionType.Button, "<Keyboard>/space");
            map.Enable();
        }

        public void Poll()
        {
            if (disposed) return;
            var point = pointer.ReadValue<Vector2>();
            var inside = point.x >= 0 && point.x < Screen.width && point.y >= 0 && point.y < Screen.height;
            var context = new InputContext(gate.IsPointerOverUI(point.x, point.y), gate.IsModalOpen, gate.IsStationDragging, inside);
            var permitted = InputRoutingPolicy.CanCameraNavigate(context);
            if (pan.WasPressedThisFrame()) panCaptured = permitted;
            if (!pan.IsPressed() || !permitted) panCaptured = false;
            var movement = panCaptured ? delta.ReadValue<Vector2>() : Vector2.zero;
            camera.Navigate(movement.x, movement.y, permitted ? zoom.ReadValue<float>() : 0);
            if (pause.WasPressedThisFrame() && !gate.IsModalOpen && !gate.IsKeyboardCaptured)
            {
                if (session.Snapshot.IsPaused) session.Execute(HarnessCommand.Resume);
                else session.Execute(HarnessCommand.ToggleManualPause);
            }
        }

        public void CancelGesture() => panCaptured = false;
        public void Dispose()
        {
            if (disposed) return;
            disposed = true; panCaptured = false;
            map.Disable(); map.Dispose();
        }
    }
}
