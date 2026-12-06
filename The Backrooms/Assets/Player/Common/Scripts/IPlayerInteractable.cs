using UnityEngine;

namespace Backrooms
{
    // 데스크톱(키보드·마우스) 테스트에서 손을 뻗어 "닿았을 때" 실행되는 동작. (카드 집기, 버튼 누르기, 리더기 패널 터치)
    // VR에서는 각 컴포넌트가 XR Interactable 이벤트 · 손 근접 판정으로 같은 동작을 실행한다.
    public interface IPlayerInteractable
    {
        void Interact(DesktopPlayerControls player);
    }

    // 손으로 잡은 채 끌어서 움직이는 물체. (서랍 손잡이, 문)
    // hand: 잡고 있는 손 위치. VR에서는 컨트롤러, 데스크톱에서는 마우스 버튼을 누르는 동안 카메라를 따라 움직이는 가상 손.
    public interface IHandGrabbable
    {
        void BeginHandGrab(Transform hand);
        void EndHandGrab(Transform hand);
    }
}
