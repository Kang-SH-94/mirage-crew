// =============================================================================
// IHallucinationViewSender.cs
// 역할: 서버 역할(HallucinationAuthority)이 "이 사람에게만 보여 줄 목록"을 보낼 때 쓰는 약속(인터페이스).
// 붙이는 곳: 어디에도 붙이지 않는다. HallucinationNetworkChannel(대원 프리팹)이 이 약속을 지킨다.
//
// 왜 인터페이스로 나눴나: 환각 규칙 코드가 네트워크 코드(Netcode)를 몰라도 되게 하려고.
//   서버 역할은 "보내 줘"만 부르고, 어떻게 네트워크로 가는지는 통로 쪽이 맡는다.
// =============================================================================
public interface IHallucinationViewSender
{
    /// <summary>이 통로의 주인 한 사람에게만 목록을 보낸다.</summary>
    void SendView(HallucinationViewData data);
}
