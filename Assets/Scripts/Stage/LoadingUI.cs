using UnityEngine;

/// <summary>
/// 스테이지 세팅 중 표시하는 로딩 UI.
/// Canvas 하위 패널을 켜고 끄는 단순 컨트롤러.
/// </summary>
public class LoadingUI : MonoBehaviour
{
    [SerializeField] GameObject root;
    [SerializeField] string statusMessage = "Setting rope...";

    bool visible;

    public bool IsVisible => visible;
    public string StatusMessage => statusMessage;

    void Awake()
    {
        if (root == null)
            root = gameObject;
        Hide();
    }

    public void Show(string message = null)
    {
        if (!string.IsNullOrEmpty(message))
            statusMessage = message;
        visible = true;
        if (root != null)
            root.SetActive(true);
    }

    public void Hide()
    {
        visible = false;
        if (root != null)
            root.SetActive(false);
    }

    void OnGUI()
    {
        if (!visible)
            return;

        // 루트 오브젝트가 비활성인 경우를 대비한 폴백 오버레이
        if (root != null && root.activeInHierarchy && root != gameObject)
            return;

        float w = Screen.width;
        float h = Screen.height;
        GUI.Box(new Rect(0, 0, w, h), GUIContent.none);

        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 28,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(0, h * 0.5f - 40, w, 80), statusMessage, style);
    }
}