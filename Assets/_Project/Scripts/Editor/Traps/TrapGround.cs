// =============================================================================
// TrapGround.cs  (에디터 전용)
// 역할: 함정 받침(올가미 나무, 올가미 추, 독침 바위 등)을 놓을 "땅 높이"를 어느 맵에서나 맞게 잰다.
//       예전에는 테스트 맵 땅 공식(TestMapLayout.GetSurfaceHeight)을 바로 불러서, 넓은 맵·새 테마 맵에
//       올가미나 독침 바위를 놓으면 받침이 뜨거나 묻혔다 (넓은 맵 스레드 지적, 2026-12-13).
//       이제는 실제 땅 메시 충돌체에 위에서 광선을 쏴서 잰다 (CLAUDE.md 1번: 실제 메시 면에 붙인다).
// 붙이는 곳: 어디에도 붙이지 않는다. 함정 모양 빌더(GroundTrapShapes, RiggedTrapShapes)가 부른다.
//
// "땅"으로 치는 것: 이름이 "Terrain"(테스트 맵 지형) 또는 "Ground"(넓은 맵·지역 땅)인 오브젝트와 그 바로 아래 조각.
// 바위·나무·소품에 맞은 것은 건너뛴다 (받침이 바위 위에 올라가 뜨지 않게).
// 땅을 못 찾으면(충돌체가 아직 없을 때) 예전처럼 테스트 맵 공식을 쓴다.
// =============================================================================
using UnityEngine;

public static class TrapGround
{
    private const float RayStartHeight = 300f; // 맵의 어떤 땅보다 높은 곳에서 아래로 쏜다

    /// <summary>(x, z)의 땅 높이. 실제 땅 충돌체 → 없으면 테스트 맵 공식.</summary>
    public static float HeightAt(float x, float z)
    {
        Physics.SyncTransforms(); // 방금 옮긴 받침·함정 위치를 광선 검사에 반영
        Vector3 from = new Vector3(x, RayStartHeight, z);
        // 맵을 만들 때 몇 번만 부르는 에디터 도구라 배열을 새로 받아도 괜찮다 (게임 중에는 쓰지 않는다)
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, RayStartHeight * 2f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            // 여러 겹(동굴 천장 위 땅 등)에 맞으면 가장 높은 땅을 쓴다
            if (IsGround(hits[i].collider.transform) && hits[i].point.y > best)
            {
                best = hits[i].point.y;
            }
        }
        return best > float.MinValue ? best : TestMapLayout.GetSurfaceHeight(x, z);
    }

    /// <summary>이 충돌체가 땅(지형·땅 조각)인지. 바위·나무·벽이면 false. 길목 폭을 잴 때 "막힌 곳"을 가려내는 데 쓴다.</summary>
    public static bool IsGroundCollider(Collider collider)
    {
        return IsGround(collider.transform);
    }

    private static bool IsGround(Transform t)
    {
        return IsGroundName(t.name) || (t.parent != null && IsGroundName(t.parent.name));
    }

    private static bool IsGroundName(string name)
    {
        return name == "Terrain" || name == "Ground";
    }
}
