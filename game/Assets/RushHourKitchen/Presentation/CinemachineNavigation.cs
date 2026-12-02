using System;
using RHK.Application.Contracts;
using Unity.Cinemachine;
using UnityEngine;

namespace RHK.Presentation
{
    /// <summary>G1 camera adapter. Values are diagnostic scene settings, not final balance.</summary>
    public sealed class CinemachineNavigation : ICameraNavigation
    {
        private readonly CinemachineCamera camera;
        private readonly Vector3 origin;
        private readonly float minZoom, maxZoom, panLimit;

        public CinemachineNavigation(CinemachineCamera camera, float minZoom = 2, float maxZoom = 12, float panLimit = 5)
        {
            this.camera = camera ?? throw new ArgumentNullException(nameof(camera));
            if (minZoom <= 0 || maxZoom < minZoom || panLimit < 0) throw new ArgumentOutOfRangeException(nameof(minZoom));
            this.minZoom = minZoom; this.maxZoom = maxZoom; this.panLimit = panLimit;
            origin = camera.transform.position;
        }

        public void Navigate(float panX, float panY, float zoom)
        {
            if (camera == null) return;
            var lens = camera.Lens;
            // Input System's UniformAcrossAllPlatforms profile reports wheel steps,
            // not the legacy Windows 120-unit delta.
            lens.OrthographicSize = Mathf.Clamp(lens.OrthographicSize - zoom * .4f, minZoom, maxZoom);
            camera.Lens = lens;
            var right = camera.transform.right; right.y = 0; right.Normalize();
            var up = Vector3.Cross(right, Vector3.up).normalized;
            var next = camera.transform.position - (right * panX + up * panY) * (lens.OrthographicSize * .002f);
            next.x = Mathf.Clamp(next.x, origin.x - panLimit, origin.x + panLimit);
            next.z = Mathf.Clamp(next.z, origin.z - panLimit, origin.z + panLimit);
            camera.transform.position = next;
        }
    }
}
