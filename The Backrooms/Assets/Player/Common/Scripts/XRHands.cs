using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Backrooms
{
    // 양손(컨트롤러 · 포크 포인트) 위치를 모아 둔다. 버튼을 손끝으로 누르는 판정처럼 "손이 가까이 왔는지"만 볼 때 쓴다.
    public static class XRHands
    {
        static readonly List<Transform> points = new List<Transform>();
        static float nextRefresh = -1f;

        public static IReadOnlyList<Transform> Points
        {
            get
            {
                if (Time.unscaledTime >= nextRefresh)
                {
                    nextRefresh = Time.unscaledTime + 2f;
                    points.Clear();
                    foreach (var interactor in Object.FindObjectsOfType<XRBaseInteractor>())
                    {
                        var attach = interactor.attachTransform != null ? interactor.attachTransform : interactor.transform;
                        if (!points.Contains(attach)) points.Add(attach);
                    }
                }
                points.RemoveAll(p => p == null);
                return points;
            }
        }

        // 손 중 하나라도 world 위치에서 radius 안에 들어와 있으면 true
        public static bool AnyWithin(Vector3 world, float radius)
        {
            float r2 = radius * radius;
            foreach (var p in Points)
                if (p.gameObject.activeInHierarchy && (p.position - world).sqrMagnitude < r2) return true;
            return false;
        }
    }
}
