using System.Collections;
using RootMotion.FinalIK;
using UnityEngine;
using UnityEngine.XR;

namespace RootMotion.Demos
{
    public class AutoVRIKCalibrator : MonoBehaviour
    {
        public VRIK ik;
        public VRIKCalibrator.Settings settings;

        [Header("追踪点")]
        public Transform headTracker;
        public Transform bodyTracker;
        public Transform leftHandTracker;
        public Transform rightHandTracker;
        public Transform leftFootTracker;
        public Transform rightFootTracker;

        [Header("自动校准")]
        public bool calibrateOnStart = true;
        [Min(0f)] public float startDelay = 0.5f;

        private SkinnedMeshRenderer[] avatar;
        private bool visible, calibrated;

        private void Awake()
        {
            if (!calibrateOnStart || !ik || !headTracker) return;
            avatar = ik.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SetVisible(false);
        }

        private IEnumerator Start()
        {
            if (avatar == null) yield break;
            // 首次加载和摘下头显期间，默认位姿会把衣领放到相机内。
            // 等到有连续稳定的真实头部位姿再调整人体比例。
            var poll = new WaitForSecondsRealtime(0.1f);
            float since = -1f;
            while (ik && headTracker)
            {
                var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                bool tracked = head.isValid && headTracker.gameObject.activeInHierarchy &&
                    (!head.TryGetFeatureValue(CommonUsages.isTracked, out bool valid) || valid);
                if (!tracked) since = -1f;
                else if (since < 0f) since = Time.unscaledTime;
                else if (!calibrated && Time.unscaledTime - since >= startDelay && ik.solver.initiated)
                    PerformCalibration();

                if (visible != (tracked && calibrated)) SetVisible(tracked && calibrated);
                yield return poll;
            }
        }

        private void SetVisible(bool show)
        {
            visible = show;
            foreach (var part in avatar)
                if (part) part.forceRenderingOff = !show;
        }

        public void PerformCalibration()
        {
            if (!ik || !headTracker || !ik.solver.initiated) return;
            VRIKCalibrator.Calibrate(ik, settings, headTracker, bodyTracker, leftHandTracker,
                rightHandTracker, leftFootTracker, rightFootTracker);
            calibrated = true;
        }

        private void OnDestroy()
        {
            if (avatar != null) SetVisible(true);
        }
    }
}
