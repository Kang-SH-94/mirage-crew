// =============================================================================
// LocalizedText.cs
// 역할: 글자(Text)에 번역표 키를 적어 두면, 현재 언어의 글자로 채우고 언어가 바뀌면 다시 채운다.
// 붙이는 곳: 글자가 바뀌지 않는 이름표(메뉴 제목, 항목 이름, 버튼 글자)가 있는 Text 오브젝트.
//            숫자가 들어가는 글자(체력, 골드)는 각 화면 스크립트가 직접 채운다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public class LocalizedText : MonoBehaviour
{
    [SerializeField, Tooltip("번역표(Strings.csv)의 키. 예: options.title")]
    private string key;

    private Text text;

    public void SetKey(string newKey)
    {
        key = newKey;
        Refresh();
    }

    private void Awake()
    {
        text = GetComponent<Text>();
    }

    private void OnEnable()
    {
        Localization.LanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= Refresh;
    }

    private void Refresh()
    {
        if (text != null && !string.IsNullOrEmpty(key))
        {
            text.text = Localization.Get(key);
        }
    }
}
