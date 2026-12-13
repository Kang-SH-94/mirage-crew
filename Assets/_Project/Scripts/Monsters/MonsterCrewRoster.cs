// =============================================================================
// MonsterCrewRoster.cs
// 역할: 몬스터 서버 역할이 보는 "지금 방 안의 대원 목록". 누가 어디 있고, 쓰러졌는지, 랜턴을 들었는지.
// 붙이는 곳: 어디에도 붙이지 않는다. MonsterDirector가 하나 만들어 들고 있다 (서버 역할 PC에서만 쓴다).
//
// 대원 한 명 = MonsterCrewMember.
//   - 이 PC의 나: 씬의 Player(이동, 체력, 랜턴)를 직접 읽는다.
//   - 참가자: 네트워크 대원(NetworkCrewAvatar)과 그 통로(MonsterNetworkChannel)를 읽는다.
//     위치·방향은 NetworkTransform이, 쓰러짐·속도는 NetworkCrewAvatar가, 랜턴은 통로가 이미 받아 둔 값이다.
// 두 경우를 하나의 모양으로 감싸서 몬스터 두뇌는 누가 나이고 누가 참가자인지 신경 쓰지 않는다.
//
// 성능: 목록은 사람이 들어오고 나갈 때만 바뀐다. 매 프레임에는 읽기만 하고 새로 만들지 않는다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class MonsterCrewMember
{
    // 접속 번호. 혼자 하기와 방장 자신은 0.
    public readonly ulong clientId;
    public readonly bool isLocal;

    // 몸 가운데(발 + 1m) 위치를 가진 Transform. 나는 Player, 참가자는 그 사람 대원.
    private readonly Transform body;

    // 이 PC의 나일 때만
    private readonly PlayerMovement localMovement;
    private readonly PlayerHealth localHealth;
    private readonly LanternRaise localLantern;

    // 참가자일 때만
    private readonly NetworkCrewAvatar remoteAvatar;
    public readonly MonsterNetworkChannel remoteChannel;

    // 여우가 노리는 조건: 느린 채로 있기 시작한 시각 (빠르게 움직이면 -1)
    public float slowSinceTime = -1f;

    public MonsterCrewMember(ulong clientId, PlayerMovement movement, PlayerHealth health, LanternRaise lantern)
    {
        this.clientId = clientId;
        isLocal = true;
        body = movement.transform;
        localMovement = movement;
        localHealth = health;
        localLantern = lantern;
    }

    public MonsterCrewMember(ulong clientId, NetworkCrewAvatar avatar, MonsterNetworkChannel channel)
    {
        this.clientId = clientId;
        isLocal = false;
        body = avatar.transform;
        remoteAvatar = avatar;
        remoteChannel = channel;
    }

    /// <summary>몸 가운데 위치 (발에서 1m 위).</summary>
    public Vector3 Position => body.position;

    /// <summary>발 위치.</summary>
    public Vector3 FeetPosition => body.position + Vector3.down;

    /// <summary>눈 위치 (석상을 보고 있는지 가림 검사에 쓴다). 카메라 눈높이와 같게 몸 가운데 + 0.7m.</summary>
    public Vector3 EyePosition => body.position + new Vector3(0f, 0.7f, 0f);

    /// <summary>보는 좌우 방향 (도). 1인칭이라 몸 방향 = 카메라 좌우 방향.</summary>
    public float Yaw => body.eulerAngles.y;

    public bool IsDowned => isLocal ? localHealth != null && localHealth.IsDead : remoteAvatar != null && remoteAvatar.IsDowned;

    public float Speed => isLocal ? localMovement.HorizontalSpeed : (remoteAvatar != null ? remoteAvatar.HorizontalSpeed : 0f);

    public bool IsLanternRaised => isLocal
        ? localLantern != null && localLantern.IsRaised
        : remoteChannel != null && remoteChannel.IsLanternRaised;

    /// <summary>랜턴을 손에 들었는지 (장비). 맨손이면 false. 숨길 정보가 아니라 통로가 모두에게 알린다.</summary>
    public bool IsLanternHeld => isLocal
        ? localLantern != null && localLantern.IsEquipped
        : remoteChannel != null && remoteChannel.IsLanternHeld;

    /// <summary>
    /// 랜턴 불빛이 보이는지 (빛먹이 무리가 노리는 빛). 내 PC는 실제 불꽃(덮여 꺼짐·연료 포함), 남은 "들었는지"로 본다.
    /// 남의 덮임 상태는 방장이 직접 정한 결과라 따로 알 필요가 없다 (덮은 무리는 한동안 쉰다).
    /// </summary>
    public bool IsLanternLit => isLocal
        ? localLantern != null && localLantern.HasFlame
        : remoteChannel != null && remoteChannel.IsLanternHeld;

    /// <summary>대원 Transform이 사라졌는지 (나간 직후 한 프레임 등). 사라졌으면 몬스터가 건너뛴다.</summary>
    public bool IsValid => body != null;
}

public class MonsterCrewRoster
{
    // 최대 8명이라 처음부터 8칸. List는 칸이 모자랄 때만 새 메모리를 쓰므로 그 뒤로는 할당이 없다.
    private readonly List<MonsterCrewMember> members = new List<MonsterCrewMember>(8);

    public int Count => members.Count;

    public MonsterCrewMember this[int index] => members[index];

    public void Add(MonsterCrewMember member)
    {
        Remove(member.clientId); // 같은 사람이 두 번 들어오지 않게
        members.Add(member);
    }

    public void Remove(ulong clientId)
    {
        for (int i = members.Count - 1; i >= 0; i--)
        {
            if (members[i].clientId == clientId)
            {
                members.RemoveAt(i);
            }
        }
    }

    /// <summary>참가자만 모두 뺀다 (방이 닫혀 혼자 하기로 돌아갈 때).</summary>
    public void RemoveAllRemote()
    {
        for (int i = members.Count - 1; i >= 0; i--)
        {
            if (!members[i].isLocal)
            {
                members.RemoveAt(i);
            }
        }
    }

    public MonsterCrewMember Find(ulong clientId)
    {
        for (int i = 0; i < members.Count; i++)
        {
            if (members[i].clientId == clientId)
            {
                return members[i];
            }
        }
        return null;
    }

    /// <summary>
    /// 매 프레임 서버 역할이 부른다: 여우가 노리는 조건("느린 채로 몇 초")을 위해 느려지기 시작한 시각을 적는다.
    /// </summary>
    public void UpdateSlowTimers(float now, float slowSpeed)
    {
        for (int i = 0; i < members.Count; i++)
        {
            MonsterCrewMember member = members[i];
            if (!member.IsValid || member.IsDowned || member.Speed > slowSpeed)
            {
                member.slowSinceTime = -1f;
            }
            else if (member.slowSinceTime < 0f)
            {
                member.slowSinceTime = now;
            }
        }
    }
}
