// =============================================================================
// PhantomObject.cs
// 역할: 환각 화면에만 추가로 그려지는 물체 하나 (함정 모양 또는 보물 모양).
//       플레이어가 닿으면 HallucinationView에 알리고, 서버가 "신기루"라고 하면 천천히 사라진다.
// 붙이는 곳: 풀(pool)에 미리 만들어 둔 물체. Trigger Collider와 겉모습 자식(Visual)이 있어야 한다.
//
// 이 스크립트에는 "나는 가짜다"라는 값이 없다. 만졌을 때 무슨 일이 일어날지는 서버가 정한다.
// 겉모습은 진짜 함정·보물과 똑같이 맵 빌더가 같은 함수로 만든다.
//
// 성능: 평소에는 이 컴포넌트를 꺼 둬서(enabled = false) Update가 아예 불리지 않는다.
//       사라지는 연출 중에만 켠다. (꺼진 컴포넌트에도 OnTriggerEnter는 유니티가 불러 준다)
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PhantomObject : MonoBehaviour
{
    [SerializeField, Tooltip("겉모습 자식. 흔들림과 사라짐 연출은 이것만 움직인다 (밟는 범위는 그대로)")]
    private Transform visual;

    [SerializeField, Tooltip("나타날 때 발밑 비탈에 맞춰 기울일지 (땅에 깔리는 가짜 함정 판). 보물은 끈다")]
    private bool alignToGround;

    [SerializeField, Tooltip("사라지는 데 걸리는 시간 (초). 번쩍임 없이 천천히")]
    private float dispelDuration = 1.2f;

    [SerializeField, Tooltip("사라지면서 위로 떠오르는 높이 (미터). 아지랑이가 흩어지는 느낌")]
    private float dispelRise = 0.3f;

    [SerializeField, Tooltip("신기루 함정(가짜 보물)이 모래로 부서지는 시간 (초). 사라짐보다 빠르게")]
    private float crumbleDuration = 0.35f;

    [SerializeField, Tooltip("부서지면서 아래로 내려앉는 높이 (미터). 모래가 흘러내리는 느낌")]
    private float crumbleSink = 0.25f;

    [SerializeField, Tooltip("가짜 함정이 땅으로 녹아드는 시간 (초). 밟는 순간 '어? 없네'가 느껴질 만큼 짧고, 번쩍임 없이")]
    private float meltDuration = 0.7f;

    [SerializeField, Tooltip("녹아들며 가라앉는 깊이 (미터)")]
    private float meltSink = 0.08f;

    public int SightingId { get; private set; }
    public Transform Visual => visual;
    public bool IsInUse => gameObject.activeSelf;

    private HallucinationView owner;
    private Collider touchCollider;
    private Vector3 visualBaseScale;
    private Vector3 visualBasePosition;
    private float dispelElapsed;
    private bool isDispelling;
    // 이번 사라짐의 시간과 위아래 이동. 신기루면 천천히 떠오르고, 신기루 함정이면 빠르게 내려앉는다.
    private float currentDuration;
    private float currentRise;
    // 납작해지며 녹는지 (가짜 함정). 아니면 고르게 줄어든다.
    private bool flattenWhileVanishing;

    public void Init(HallucinationView view)
    {
        owner = view;
        touchCollider = GetComponent<Collider>();
        visualBaseScale = visual.localScale;
        visualBasePosition = visual.localPosition;
        enabled = false;
    }

    public void Show(int sightingId, Vector3 position, float yawDegrees)
    {
        SightingId = sightingId;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
        if (alignToGround)
        {
            GroundAlign.Align(transform, 0.5f, 0.012f); // 가짜 함정 판도 진짜처럼 비탈에 맞춰 눕힌다 (튀어나오면 티가 난다)
        }
        visual.localScale = visualBaseScale;
        visual.localPosition = visualBasePosition;
        isDispelling = false;
        touchCollider.enabled = true;
        enabled = false;
        // 자리를 먼저 옮긴 뒤 켠다. 보물의 FloatingSpin이 켜질 때(OnEnable) 이 위치를 기준으로 잡는다.
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        isDispelling = false;
        enabled = false;
        gameObject.SetActive(false);
    }

    /// <summary>천천히 줄어들며 떠올라 사라진다 (가짜 함정을 밟았을 때).</summary>
    public void BeginDispel()
    {
        AudioDirector.PlaySfx(SfxNames.PhantomVanish, transform.position, 0.8f);
        StartVanish(dispelDuration, dispelRise);
    }

    /// <summary>
    /// 땅으로 녹아들며 사라진다 (가짜 함정을 밟았을 때). 높이가 먼저 납작해지고 폭은 조금만 줄어,
    /// 아지랑이가 땅에 스며들듯 보인다. 모래 먼지는 HallucinationView가 같이 낸다.
    /// </summary>
    public void BeginMelt()
    {
        StartVanish(meltDuration, -meltSink);
        flattenWhileVanishing = true;
    }

    /// <summary>빠르게 부서져 내려앉으며 사라진다 (가짜 보물 = 신기루 함정).</summary>
    public void BeginCrumble()
    {
        AudioDirector.PlaySfx(SfxNames.PhantomCrumble, transform.position, 0.9f);
        StartVanish(crumbleDuration, -crumbleSink);
    }

    private void StartVanish(float duration, float rise)
    {
        currentDuration = Mathf.Max(0.05f, duration);
        currentRise = rise;
        flattenWhileVanishing = false;
        isDispelling = true;
        dispelElapsed = 0f;
        touchCollider.enabled = false; // 사라지는 중에 다시 닿아도 신호를 보내지 않게
        enabled = true;                // 이때만 Update를 돌린다
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isDispelling)
        {
            return;
        }
        // 플레이어(이 컴퓨터의 캐릭터)가 닿았을 때만 알린다. out _ = 꺼낸 값은 쓰지 않는다는 뜻.
        if (!other.TryGetComponent(out PlayerMovement movement))
        {
            return;
        }
        owner.ReportTouch(this, movement);
    }

    private void Update()
    {
        dispelElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(dispelElapsed / currentDuration);
        // SmoothStep: 처음과 끝이 부드러운 0→1 곡선. 툭 끊기지 않고 스르르 줄어든다.
        float eased = Mathf.SmoothStep(0f, 1f, t);
        if (flattenWhileVanishing)
        {
            // 높이는 끝까지 0으로, 폭은 30%만 줄인다 (땅에 녹아드는 모양)
            float width = 1f - 0.3f * eased;
            visual.localScale = new Vector3(visualBaseScale.x * width, visualBaseScale.y * (1f - eased), visualBaseScale.z * width);
        }
        else
        {
            visual.localScale = visualBaseScale * (1f - eased);
        }
        visual.localPosition = visualBasePosition + Vector3.up * (currentRise * eased);

        if (t >= 1f)
        {
            Hide();
        }
    }
}
