// =============================================================================
// SnareMotion.cs
// 역할: 올가미의 움직임. 밟으면 나무 갈래에 얹어 둔 추(돌)가 떨어지며, 가지 끝을 지나는 밧줄이
//       고리로 발목을 낚아채 사람을 거꾸로 매달아 올린다. 매달린 채 대롱대롱 흔들리다가 매듭이 미끄러져 풀리면
//       사람은 머리부터 떨어지고, 빈 고리는 가지 끝에 늘어져 남는다.
//       (예전 모양: 덤불에서 휜 어린나무가 튕겨 오름. 다른 곳에 없는 나무라 티가 나서 숲 나무 + 추 방식으로 바꿨다.
//        어린나무(sapling)를 연결하면 예전처럼 나무가 휘었다 펴지는 움직임도 그대로 쓸 수 있다)
// 붙이는 곳: 올가미 함정 오브젝트 (Trap과 같이). TrapShapeBuilder가 자동으로 붙이고 연결한다.
//
// 역할 나누기:
//   이 파일은 "보이는 움직임"과 "지금 발목이 어디 있어야 하는지"만 계산한다.
//   실제로 사람을 매달고 떨어뜨리고 피해를 주는 것은 Trap이 TryGetHoldAnkle을 물어보고 한다.
//   (환각의 가짜 올가미는 Trap이 없어서 나무만 튀어 오르고 아무도 매달지 않는다)
//
// 구조: 어린나무(sapling)는 뿌리 쪽이 기준점이라 Z축으로 돌리면 휘었다 펴진다.
//       밧줄(rope)은 나무 끝(saplingTip)과 고리(loop)를 잇는 가는 원기둥이라, 둘이 움직이면 매 프레임 다시 늘인다.
// =============================================================================
using UnityEngine;

public class SnareMotion : TrapMotion
{
    [Header("연결")]
    [SerializeField, Tooltip("(선택) 휘었다 펴지는 어린나무 (뿌리가 기준점). 비워 두면 가지는 움직이지 않는다")]
    private Transform sapling;

    [SerializeField, Tooltip("가지 끝. 밧줄이 지나가는 곳이자 사람이 매달리는 곳")]
    private Transform saplingTip;

    [SerializeField, Tooltip("(선택) 떨어지며 사람을 끌어올리는 추")]
    private Transform counterweight;

    [SerializeField, Tooltip("(선택) 추 밧줄이 묶인 곳 (줄기 위)")]
    private Transform counterweightAnchor;

    [SerializeField, Tooltip("(선택) 추와 묶인 곳을 잇는 밧줄 (원기둥)")]
    private Transform counterweightRope;

    [SerializeField, Tooltip("추가 떨어지는 거리 (미터). 땅에 닿는 높이에 맞춘다")]
    private float counterweightDrop = 2.5f;

    [SerializeField, Tooltip("장전된 동안만 보이는 것 (땅을 따라 놓인 밧줄, 말뚝 줄)")]
    private GameObject[] armedOnlyParts;

    [SerializeField, Tooltip("발동한 뒤에만 보이는 것 (곧게 당겨진 밧줄, 끊어진 줄 끝)")]
    private GameObject[] sprungOnlyParts;

    [SerializeField, Tooltip("풀 속에 놓인 밧줄 고리")]
    private Transform loop;

    [SerializeField, Tooltip("나무 끝과 고리를 잇는 밧줄 (원기둥)")]
    private Transform rope;

    [Header("모양")]
    [SerializeField, Tooltip("평소 어린나무가 휘어 있는 각도 (도). 나무 끝이 고리 바로 위에 오게 맞춘다")]
    private float bentAngle = 78f;

    [SerializeField, Tooltip("사람이 매달렸을 때 나무가 무게로 휘는 각도 (도)")]
    private float hangAngle = 22f;

    [SerializeField, Tooltip("밧줄이 풀려 가벼워진 나무가 튀어 오르는 각도 (도). 0이면 똑바로 선다")]
    private float releasedAngle = 6f;

    [SerializeField, Tooltip("매달렸을 때 나무 끝에서 발목까지 밧줄 길이 (미터)")]
    private float hangRopeLength = 0.45f;

    [SerializeField, Tooltip("밧줄 굵기 (미터)")]
    private float ropeThickness = 0.025f;

    [SerializeField, Tooltip("발목을 조였을 때 고리 크기 배율")]
    private float tightLoopScale = 0.35f;

    [SerializeField, Tooltip("고리가 조이는 발목 높이 (발바닥에서 미터)")]
    private float ankleHeight = 0.22f;

    [SerializeField, Tooltip("켜면 풀린 뒤 다시 휘지 않고 가지는 선 채로, 빈 고리는 매달린 채로 남는다 (한 번 쓰는 함정)")]
    private bool staysSprung = true;

    [Header("시간")]
    [SerializeField, Tooltip("나무가 튕겨 올라 사람을 거꾸로 들어 올리는 시간 (초)")]
    private float snapTime = 0.35f;

    [SerializeField, Tooltip("거꾸로 매달아 두는 시간 (초). 끝나면 매듭이 풀려 떨어진다")]
    private float holdTime = 2f;

    [SerializeField, Tooltip("풀린 뒤 나무가 튀어 올랐다가 잠시 서 있는 시간 (초)")]
    private float releasedPause = 1.2f;

    [SerializeField, Tooltip("나무가 다시 휘어 고리가 제자리로 돌아가는 시간 (초)")]
    private float rebendTime = 1.6f;

    public override TrapKind Kind => TrapKind.Snare;

    private Vector3 loopRestPosition;
    private Vector3 loopRestScale;
    private Quaternion loopRestRotation;

    // 이번 발동에서 계산한 값. Trap이 TryGetHoldAnkle로 읽어 간다.
    private Vector3 victimAnkleStart; // 밟은 순간 발목 (월드)
    private Vector3 currentAnkle;     // 지금 발목이 있어야 할 곳 (월드)
    private float currentUpsideDown;  // 0 = 똑바로, 1 = 거꾸로
    private bool isHolding;           // 아직 매달고 있는지
    private Vector3 releasedLoopWorld; // 풀린 순간 고리 위치 (월드). 거기서 나무 끝 아래로 늘어진다
    private Quaternion loopRestWorldRotation; // 땅에 누운 고리 방향
    private Quaternion loopHangRotation;      // 매달렸을 때 고리 방향 (세로로 선다)
    private Vector3 counterweightRest;        // 갈래 위에 얹힌 추 자리 (로컬)

    protected override void Awake()
    {
        base.Awake();
        loopRestPosition = loop.localPosition;
        loopRestScale = loop.localScale;
        loopRestRotation = loop.localRotation;
        loopRestWorldRotation = loop.rotation;
        // 고리 메시는 Y축이 구멍 방향이라 땅에 누워 있다. 매달리면 구멍이 옆을 보게(고리가 세로로 서게) 돌린다.
        // 예전엔 들려 올라가도 땅에 누운 모양 그대로라 어색했다 (테스트 지적).
        Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.0001f)
        {
            flatForward = Vector3.forward;
        }
        loopHangRotation = Quaternion.FromToRotation(Vector3.up, flatForward.normalized);
        if (counterweight != null)
        {
            counterweightRest = counterweight.localPosition;
        }
        SetArmedLook(true);
        if (impactDelay <= 0f)
        {
            impactDelay = 0.02f; // 밟자마자 낚아챈다
        }
        SetSaplingAngle(bentAngle);
        UpdateRope();
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
        victimAnkleStart = victimPosition + Vector3.up * ankleHeight;
        currentAnkle = victimAnkleStart;
        currentUpsideDown = 0f;
        isHolding = true;
        SetArmedLook(false);
    }

    protected override bool UpdateMotion(float time)
    {
        if (time < snapTime)
        {
            // 1) 낚아채기: 나무가 확 펴지고, 발목이 나무 끝 아래로 끌려 올라가며 몸이 뒤집힌다.
            float t = EaseOut(time / snapTime);
            SetSaplingAngle(Mathf.Lerp(bentAngle, hangAngle, t));
            SetCounterweightDrop(t);
            Vector3 hangPoint = saplingTip.position + Vector3.down * hangRopeLength;
            currentAnkle = Vector3.Lerp(victimAnkleStart, hangPoint, t);
            // SmoothStep: 처음과 끝이 부드럽다. 몸이 휙 넘어가는 느낌.
            currentUpsideDown = Mathf.SmoothStep(0f, 1f, time / snapTime);
            PlaceLoopAt(currentAnkle, t);
        }
        else if (time < snapTime + holdTime)
        {
            // 2) 매달림: 무게 때문에 나무가 출렁이다 잦아들고, 몸은 나무 끝 아래에 대롱대롱.
            float holdT = time - snapTime;
            float bounce = Mathf.Sin(holdT * 11f) * 7f * Mathf.Exp(-holdT * 2.5f);
            float breathe = Mathf.Sin(holdT * 2.2f) * 1.5f; // 몸부림 때문에 조금씩 계속 움직임
            SetSaplingAngle(hangAngle + bounce + breathe);
            // 가지가 움직이지 않는 나무에서는 밧줄이 출렁이는 만큼 몸을 위아래로 조금 흔든다 (각도 1도 = 2cm)
            float ropeBounce = sapling == null ? (bounce + breathe) * 0.02f : 0f;
            currentAnkle = saplingTip.position + Vector3.down * (hangRopeLength + ropeBounce);
            currentUpsideDown = 1f;
            PlaceLoopAt(currentAnkle, 1f);
        }
        else
        {
            // 3) 풀림: 매듭이 미끄러져 사람이 떨어진다. 가벼워진 나무가 튀어 오르고 빈 고리가 흔들린다.
            if (isHolding)
            {
                isHolding = false;
                releasedLoopWorld = loop.position;
            }
            float releaseT = time - snapTime - holdTime;
            if (releaseT < releasedPause)
            {
                float t = EaseOut(Mathf.Clamp01(releaseT / 0.25f));
                float wobble = Mathf.Sin(releaseT * 13f) * 8f * Mathf.Exp(-releaseT * 3f);
                SetSaplingAngle(Mathf.Lerp(hangAngle, releasedAngle, t) + wobble);
                // 빈 고리는 풀린 채 나무 끝 아래에 늘어진다 (조금 더 길게, 고리가 다시 벌어짐).
                Vector3 dangle = saplingTip.position + Vector3.down * (hangRopeLength + 0.25f);
                loop.position = Vector3.Lerp(releasedLoopWorld, dangle, t);
                loop.localScale = Vector3.Lerp(loopRestScale * tightLoopScale, loopRestScale * 0.7f, t);
                loop.rotation = loopHangRotation;
            }
            else if (staysSprung)
            {
                // 4) 한 번 쓰는 올가미: 튕긴 가지와 늘어진 고리가 그대로 남는다 (다른 사람에게는 "여기 함정 있었다"는 흔적)
                UpdateRope();
                return true;
            }
            else
            {
                // 4) 다시 장전: 나무가 천천히 휘고 고리가 풀 속 제자리로 돌아간다.
                //    (실제로는 사람이 다시 걸어 둬야 하지만, 프로토타입에서는 다시 장전되는 모습을 단순하게 보여 준다)
                float t = Mathf.SmoothStep(0f, 1f, (releaseT - releasedPause) / rebendTime);
                SetSaplingAngle(Mathf.Lerp(releasedAngle, bentAngle, t));
                Vector3 dangle = saplingTip.position + Vector3.down * (hangRopeLength + 0.25f);
                Vector3 rest = loop.parent.TransformPoint(loopRestPosition);
                loop.position = Vector3.Lerp(dangle, rest, t);
                loop.localScale = Vector3.Lerp(loopRestScale * 0.7f, loopRestScale, t);
                loop.localRotation = Quaternion.Slerp(loop.localRotation, loopRestRotation, t);
                SetCounterweightDrop(1f - t);
                if (t >= 1f)
                {
                    SetArmedLook(true);
                    UpdateRope();
                    return true;
                }
            }
        }

        UpdateRope();
        return false;
    }

    protected override void OnResetToArmed()
    {
        isHolding = false;
        SetSaplingAngle(bentAngle);
        loop.localPosition = loopRestPosition;
        loop.localScale = loopRestScale;
        loop.localRotation = loopRestRotation;
        SetCounterweightDrop(0f);
        SetArmedLook(true);
        UpdateRope();
    }

    public override bool TryGetHoldAnkle(out Vector3 anklePosition, out float upsideDown)
    {
        anklePosition = currentAnkle;
        upsideDown = currentUpsideDown;
        return isHolding;
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        return victimPosition;
    }

    // 고리를 발목 자리에 두고, 조인 만큼 작게 만든다. 고리를 눕혀 발목을 감은 모양으로.
    private void PlaceLoopAt(Vector3 worldPosition, float tighten)
    {
        loop.position = worldPosition;
        loop.localScale = Vector3.Lerp(loopRestScale, loopRestScale * tightLoopScale, tighten);
        loop.rotation = Quaternion.Slerp(loopRestWorldRotation, loopHangRotation, tighten);
    }

    private void SetSaplingAngle(float angle)
    {
        if (sapling == null)
        {
            return; // 숲 나무 방식: 가지는 움직이지 않는다
        }
        sapling.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    // 0 = 갈래 위에 얹힘, 1 = 땅에 떨어짐
    private void SetCounterweightDrop(float amount)
    {
        if (counterweight == null)
        {
            return;
        }
        counterweight.localPosition = counterweightRest + counterweight.parent.InverseTransformVector(Vector3.down * (counterweightDrop * amount));
        if (counterweightAnchor != null && counterweightRope != null)
        {
            StretchBetween(counterweightRope, counterweightAnchor.position, counterweight.position + Vector3.up * 0.25f, ropeThickness);
        }
    }

    // 장전된 모습(땅을 따라 놓인 밧줄)과 발동한 모습(곧게 당겨진 밧줄)을 바꾼다
    private void SetArmedLook(bool armed)
    {
        SetActiveAll(armedOnlyParts, armed);
        SetActiveAll(sprungOnlyParts, !armed);
    }

    private static void SetActiveAll(GameObject[] parts, bool isActive)
    {
        if (parts == null)
        {
            return;
        }
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null)
            {
                parts[i].SetActive(isActive);
            }
        }
    }

    private void UpdateRope()
    {
        if (!rope.gameObject.activeSelf)
        {
            return; // 장전된 동안 곧은 밧줄은 숨어 있다
        }
        StretchBetween(rope, saplingTip.position, loop.position, ropeThickness);
    }
}
