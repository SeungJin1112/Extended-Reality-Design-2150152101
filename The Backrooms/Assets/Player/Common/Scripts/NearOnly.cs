using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Backrooms
{
    // 손이 실제로 닿을 만큼 가까울 때만 잡기/누르기를 허용하는 선택 필터.
    // 멀리서 레이로 카드를 끌어오거나 서랍 · 문을 여는 것을 막아, 직접 걸어가 손을 뻗게 만든다.
    public class NearOnly : IXRSelectFilter
    {
        readonly float reach;

        NearOnly(float reach) { this.reach = reach; }

        public bool canProcess => true;

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (interactor == null || interactable == null) return false;
            var hand = interactor.transform.position;
            float r2 = reach * reach;
            foreach (var col in interactable.colliders)
            {
                if (col == null || !col.enabled) continue;
                var p = col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex)
                    ? col.ClosestPoint(hand)
                    : col.bounds.ClosestPoint(hand);
                if ((p - hand).sqrMagnitude <= r2) return true;
            }
            return false;
        }

        public static void Apply(XRBaseInteractable interactable, float reach = 0.22f)
        {
            if (interactable == null) return;
            interactable.selectFilters.Add(new NearOnly(reach));
        }
    }
}
