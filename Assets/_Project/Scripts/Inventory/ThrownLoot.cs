// =============================================================================
// ThrownLoot.cs
// 역할: 손에서 던지거나 내려놓은 보물. 포물선으로 날아가 땅에 닿으면 옆으로 눕고, 누구든 E로 다시 주울 수 있다.
//       (HeldLoot가 Launch로 만든다. 맵에 미리 놓는 물체가 아니다)
// 붙이는 곳: 직접 붙이지 않는다. ThrownLoot.Launch가 새 오브젝트를 만들어 붙인다.
//
// 왜 Rigidbody(물리 엔진)를 안 쓰나: 던진 뒤 어디에 눕는지를 예측할 수 있어야 하고(서 있기만 하던 보물이 눕는 연출),
//   보물마다 물리 설정을 맞출 필요가 없어서다. 돌 던지기(StoneProjectilePool)와 같은 방식으로 직접 계산한다.
// 성능: 날아가는 동안만 Update가 일한다 (땅에 눕으면 enabled = false). 날아가는 중 프레임당 SphereCast 한 번.
// 던지는 일은 가끔이고 개수가 가방 한도(6개)로 묶여 있어서 풀 대신 Instantiate/Destroy를 쓴다.
// 가방: 던질 때 가방에서 빠지고(HeldLoot), 다시 주우면 돌아온다. 낭떠러지로 떨어지면 가방으로 자동으로 돌아온다 (영영 잃지 않게).
// =============================================================================
using UnityEngine;

public class ThrownLoot : Interactable
{
    private enum Phase
    {
        Flying,
        Resting,
    }

    // 튜닝 값. 던지는 일이 짧고 단순해서 Inspector에 노출하지 않고 상수로 둔다 (바꿀 일이 생기면 [SerializeField]로).
    private const float Gravity = 20f;            // 초당 미터 제곱. 돌(몬스터 규칙)보다 살짝 무겁게
    private const float Radius = 0.18f;           // 날아갈 때 충돌 구 반지름 (미터)
    private const float MaxFlightSeconds = 6f;    // 이 시간 넘게 날면 가방으로 되돌린다 (끼어 버린 경우)
    private const float KillHeight = -60f;        // 이 아래로 떨어지면 가방으로 되돌린다
    private const float BounceKeep = 0.3f;        // 부딪힐 때 남는 속도 비율
    private const int MaxBounces = 2;
    // 대원(Ignore Raycast = 2번 레이어)은 빼서 내 몸에 맞지 않게 한다
    private static readonly int GroundMask = ~(1 << 2);

    private LootKind kind;
    private Transform visual;
    private Phase phase = Phase.Flying;
    private Vector3 velocity;
    private Vector3 spinAxis;
    private float spinSpeed;
    private float elapsed;
    private int bounces;
    private Renderer[] renderers;
    private const float GroundSink = 0.015f;      // 놓일 때 가장 낮은 점을 땅 속으로 묻는 깊이 (떠 보이지 않게)

    /// <summary>보물을 날린다. visual은 손에서 빼낸 보물 모양 (이 오브젝트가 넘겨받는다).</summary>
    public static ThrownLoot Launch(LootKind kind, Transform visual, Vector3 position, Vector3 velocity,
        float spinStrength, PlayerInteractor interactor, PlayerInventory inventory)
    {
        GameObject root = new GameObject("ThrownLoot_" + kind);
        root.transform.position = position;
        ThrownLoot thrown = root.AddComponent<ThrownLoot>();
        thrown.kind = kind;
        thrown.visual = visual;
        thrown.velocity = velocity;
        thrown.spinAxis = Vector3.Cross(velocity.sqrMagnitude > 0.01f ? velocity.normalized : Vector3.forward, Vector3.up);
        thrown.spinSpeed = 360f * spinStrength;
        thrown.inventory = inventory;

        thrown.renderers = visual.GetComponentsInChildren<Renderer>(true); // 놓일 때 땅에 붙이려고 한 번만 모은다
        visual.SetParent(root.transform, true);
        visual.position = position; // 손에서 놓인 자리에서 시작한다
        visual.gameObject.SetActive(true);

        // 날아가는 동안에는 E로 줍지 못하게 하되, 후보 목록에는 미리 넣어 둔다 (CanInteract가 Resting일 때만 true)
        if (interactor != null)
        {
            interactor.AddCandidate(thrown);
        }
        return thrown;
    }

    private PlayerInventory inventory;

    public override string GetPromptKey(PlayerInteractor who)
    {
        PlayerInventory bag = PlayerInventory.Local;
        bool full = bag != null && bag.Data != null && bag.Data.GetLootFreeSpace() <= 0;
        return full ? "interact.pickup.full" : "interact.pickup";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 모양이 없으면(지워진 경우) 줍기 안내가 허공에 뜨므로 고르지 않는다
        return phase == Phase.Resting && visual != null && who.CarriedRelic == null
            && (who.HeldLoot == null || !who.HeldLoot.IsHolding); // HeldLoot는 늘 붙어 있는 부품이라 "들고 있는지"로 본다 (예전엔 던진 보물을 다시 못 주웠다)
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        PlayerInventory bag = PlayerInventory.Local;
        if (bag != null && bag.Data != null)
        {
            if (bag.Data.GetLootFreeSpace() <= 0)
            {
                bag.ShowNotice("loot.bagFull");
                who.FinishInteraction(this);
                return;
            }
            bag.Data.TryAdd(LootKindInfo.ToItemKind(kind), 1, out _);
        }

        // 보물 모양을 손으로 넘기고 이 오브젝트는 지운다
        Transform shape = visual;
        visual = null;
        if (who.HeldLoot != null)
        {
            who.HeldLoot.BeginHolding(kind, shape);
        }
        else if (shape != null)
        {
            Destroy(shape.gameObject);
        }
        who.FinishInteraction(this);
        Destroy(gameObject);
    }

    private void Update()
    {
        if (phase != Phase.Flying)
        {
            enabled = false;
            return;
        }

        float deltaTime = Time.deltaTime;
        elapsed += deltaTime;
        velocity += Vector3.down * (Gravity * deltaTime);
        Vector3 step = velocity * deltaTime;
        float stepLength = step.magnitude;

        if (stepLength > 0.0001f
            && Physics.SphereCast(transform.position, Radius, step / stepLength, out RaycastHit hit, stepLength, GroundMask, QueryTriggerInteraction.Ignore))
        {
            transform.position += step / stepLength * Mathf.Max(0f, hit.distance);
            // 나무 줄기(세운 캡슐 충돌체) 꼭대기는 잎 속이라, 거기 앉으면 보물이 나무 위 허공에 뜬 것처럼 보였다 (테스트 지적).
            // 캡슐에 맞으면 땅으로 치지 않고 바깥으로 밀어내 떨어지게 한다.
            bool isGround = hit.normal.y > 0.6f && !(hit.collider is CapsuleCollider);
            if (hit.collider is CapsuleCollider)
            {
                Vector3 away = transform.position - hit.collider.bounds.center;
                away.y = 0f;
                velocity = (away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward) * 2f + Vector3.down;
                bounces++;
                transform.position += velocity.normalized * 0.05f;
                return;
            }
            if (isGround && (bounces >= MaxBounces || velocity.magnitude < 3f))
            {
                Settle(hit.point, hit.normal);
                return;
            }
            // 튕긴다: 벽에 부딪히면 떨어지고, 땅이면 한두 번 통통
            velocity = Vector3.Reflect(velocity, hit.normal) * BounceKeep;
            bounces++;
            AudioDirector.PlaySfx(SfxNames.StoneHit, transform.position, 0.5f);
        }
        else
        {
            transform.position += step;
        }

        transform.Rotate(spinAxis, spinSpeed * deltaTime, Space.World);

        if (transform.position.y < KillHeight || elapsed > MaxFlightSeconds)
        {
            ReturnToBag();
        }
    }

    // 땅에 닿았다: 옆으로 눕는다. 서 있던 보물이 쓰러져 누운 모습이라 앞뒤 모양이 보인다.
    private void Settle(Vector3 point, Vector3 normal)
    {
        phase = Phase.Resting;
        enabled = false;
        AudioDirector.PlaySfx(SfxNames.StoneHit, point, 0.7f);

        // 날아온 방향을 보게 한 뒤 앞으로 90도 눕힌다 (원래 서 있던 +Y가 땅과 나란한 방향이 된다)
        Vector3 heading = velocity;
        heading.y = 0f;
        Quaternion yaw = heading.sqrMagnitude > 0.01f ? Quaternion.LookRotation(heading.normalized, Vector3.up) : transform.rotation;
        Quaternion tilt = LootHoldInfo.LiesOnSideWhenDropped(kind) ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
        transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * yaw * tilt;
        transform.position = point + normal * LootHoldInfo.GetRestLift(kind);
        // 정해 둔 높이(GetRestLift)만으로는 모양마다 뜨거나 박혔다 (누운 결정이 허공에 뜸, 테스트 지적).
        // 실제 모양의 가장 낮은 점이 땅에 닿게 높이를 맞춘다. 놓일 때 한 번만 도는 계산이다.
        GroundToLowestPoint(point.y);
    }

    private void GroundToLowestPoint(float groundY)
    {
        if (renderers == null)
        {
            return;
        }
        bool found = false;
        float lowest = 0f;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || !renderers[i].enabled)
            {
                continue;
            }
            float y = renderers[i].bounds.min.y;
            if (!found || y < lowest)
            {
                lowest = y;
                found = true;
            }
        }
        if (found)
        {
            transform.position += Vector3.up * (groundY - GroundSink - lowest);
        }
    }

    private void ReturnToBag()
    {
        // 영영 사라지지 않게 가방으로 돌려 놓는다 (던질 때 가방에서 빠졌었다)
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.TryAdd(LootKindInfo.ToItemKind(kind), 1, out _);
            inventory.ShowNotice("loot.returned", PlayerInventory.GetItemName(LootKindInfo.ToItemKind(kind)));
        }
        Destroy(gameObject);
    }
}
