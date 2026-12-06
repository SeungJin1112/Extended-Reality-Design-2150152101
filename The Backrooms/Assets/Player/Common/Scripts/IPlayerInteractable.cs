namespace Backrooms
{
    // 데스크톱(키보드·마우스) 테스트에서 E키 / 우클릭으로 상호작용할 수 있는 오브젝트.
    // VR에서는 각 컴포넌트가 XR Interactable 이벤트로 같은 동작을 실행한다.
    public interface IPlayerInteractable
    {
        void Interact(DesktopPlayerControls player);
    }
}
