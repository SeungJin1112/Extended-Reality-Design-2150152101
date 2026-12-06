using UnityEngine;
using UnityEngine.SceneManagement;

namespace Backrooms
{
    public class ZoneSceneLoader : MonoBehaviour
    {
        public string[] zoneScenes;

        void Awake()
        {
            // 구역 씬을 추가(Additive)로 불러오면 각 씬의 라이트 프로브가 합쳐지지만, 사면체 구조는 자동으로 다시 만들어지지 않는다.
            // 그대로 두면 프로브로 빛을 받는 물체(캐비닛 · 컨트롤러 · 마네킹 등)가 새까맣게 보이므로 다시 계산하게 한다.
            LightProbes.needsRetetrahedralization += Retetrahedralize;
            SceneManager.sceneLoaded += OnSceneLoaded;

            // 에디터에서 구역 씬을 모두 열어 둔 채 Play하면, 이 Awake 시점엔 다른 씬이 아직 로드 중(isLoaded=false)이다.
            // 그때 또 불러오면 같은 구역이 두 번 생기므로, 이미 존재하는(로드 중 포함) 씬은 건너뛴다.
            foreach (var scene in zoneScenes)
                if (!SceneManager.GetSceneByName(scene).IsValid())
                    SceneManager.LoadScene(scene, LoadSceneMode.Additive);
        }

        void OnDestroy()
        {
            LightProbes.needsRetetrahedralization -= Retetrahedralize;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Retetrahedralize();

        static void Retetrahedralize() => LightProbes.TetrahedralizeAsync();
    }
}
