// =============================================================================
// MapSeed.cs  (순수 C# 규칙, 엔진 없이 테스트 가능)
// 역할: 맵 하나를 만드는 "씨앗 번호". 같은 번호면 언제 만들어도 같은 맵이 나온다 (친구와 같은 맵, 버그 재현).
//       맵을 만드는 단계(바위, 나무, 소품, 함정, 보물 ...)마다 따로 뽑기 흐름(Stream)을 준다.
//       단계마다 흐름이 따로라서, 한 단계에 뽑기를 하나 더 넣어도 다른 단계의 결과는 바뀌지 않는다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 빌더가 new MapSeed(번호)로 만들고 Stream("rocks")처럼 쓴다.
// 넓은 맵(지역당 15분) 계획: 지역 번호까지 섞어 Stream("canyon/rocks")처럼 지역별·단계별로 나눈다.
// =============================================================================
using System;

public sealed class MapSeed
{
    /// <summary>씨앗 번호 (화면·로그에 보여 줄 값)</summary>
    public int Value { get; }

    public MapSeed(int value)
    {
        Value = value;
    }

    /// <summary>시간으로 새 씨앗 번호를 뽑는다 (매 판 다른 맵). 테스트·재현에는 번호를 직접 넣는다.</summary>
    public static MapSeed CreateRandom()
    {
        return new MapSeed(Environment.TickCount ^ Guid.NewGuid().GetHashCode());
    }

    /// <summary>단계 이름(예: "canyon/rocks")에 해당하는 뽑기 흐름. 같은 씨앗 + 같은 이름이면 항상 같은 순서로 뽑힌다.</summary>
    public Random Stream(string stageName)
    {
        return new Random(StreamSeed(stageName));
    }

    /// <summary>
    /// 씨앗 번호와 단계 이름을 섞어 흐름 번호를 만든다 (FNV-1a 해시).
    /// string.GetHashCode()는 실행할 때마다·PC마다 달라질 수 있어서 쓰지 않는다 (멀티에서 모두 같은 맵이어야 한다).
    /// </summary>
    public int StreamSeed(string stageName)
    {
        unchecked // 곱하다 넘치는 것은 해시에서 의도한 일이라 오류로 보지 않게 한다
        {
            uint hash = 2166136261u;
            hash = (hash ^ (uint)Value) * 16777619u;
            hash = (hash ^ (uint)(Value >> 16)) * 16777619u;
            if (stageName != null)
            {
                for (int i = 0; i < stageName.Length; i++)
                {
                    hash = (hash ^ stageName[i]) * 16777619u;
                }
            }
            return (int)hash;
        }
    }
}
