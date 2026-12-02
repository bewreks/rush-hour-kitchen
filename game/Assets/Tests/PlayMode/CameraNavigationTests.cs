using NUnit.Framework;
using RHK.Presentation;
using Unity.Cinemachine;
using UnityEngine;

namespace RHK.Tests.PlayMode
{
    public sealed class CameraNavigationTests
    {
        [Test]
        public void PM_CAMERA_001_NormalizedWheelDetentGivesVisibleReversibleZoomWithoutMovingCamera()
        {
            var go = new GameObject("QA isolated Cinemachine camera");
            try
            {
                var camera = go.AddComponent<CinemachineCamera>();
                go.transform.SetPositionAndRotation(new Vector3(3, 8, -6), Quaternion.Euler(35, 45, 0));
                var lens = camera.Lens;
                lens.OrthographicSize = 5;
                camera.Lens = lens;
                var position = go.transform.position;
                var angle = go.transform.rotation;
                var navigation = new CinemachineNavigation(camera);

                navigation.Navigate(0, 0, 1);
                float fraction = (5 - camera.Lens.OrthographicSize) / 5;
                // A diagnostic usability envelope, not an assertion of the implementation's gain.
                // One normalized detent must change scale by 5..20%, catching the legacy /120 bug.
                Assert.That(fraction, Is.InRange(.05f, .20f));
                navigation.Navigate(0, 0, -1);
                Assert.That(camera.Lens.OrthographicSize, Is.EqualTo(5).Within(.0001f));
                Assert.That(go.transform.position, Is.EqualTo(position));
                Assert.That(Quaternion.Angle(go.transform.rotation, angle), Is.LessThan(.001f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PM_CAMERA_002_WheelCannotEscapeInjectedZoomLimitsOrRotateView()
        {
            var go = new GameObject("QA camera zoom bounds");
            try
            {
                var camera = go.AddComponent<CinemachineCamera>();
                go.transform.rotation = Quaternion.Euler(35, 45, 0);
                var lens = camera.Lens;
                lens.OrthographicSize = 5;
                camera.Lens = lens;
                var angle = go.transform.rotation;
                // Deliberately non-default bounds verify configurable constraints.
                var navigation = new CinemachineNavigation(camera, minZoom: 3, maxZoom: 8);
                navigation.Navigate(0, 0, 1000);
                Assert.That(camera.Lens.OrthographicSize, Is.EqualTo(3));
                navigation.Navigate(0, 0, -1000);
                Assert.That(camera.Lens.OrthographicSize, Is.EqualTo(8));
                navigation.Navigate(0, 0, 0);
                Assert.That(camera.Lens.OrthographicSize, Is.EqualTo(8));
                Assert.That(Quaternion.Angle(go.transform.rotation, angle), Is.LessThan(.001f));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
