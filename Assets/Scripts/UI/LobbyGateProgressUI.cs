using UnityEngine;
using UnityEngine.UI;

public class LobbyGateProgressUI : MonoBehaviour
{
    [SerializeField] LobbyGate targetGate;
    [Tooltip("게이지를 표시하거나 숨길 자식 오브젝트입니다.")]
    [SerializeField] GameObject progressRoot;
    [SerializeField] Slider progressSlider;

    void Awake()
    {
        if (targetGate == null)
            targetGate = GetComponentInParent<LobbyGate>();

        if (progressSlider == null)
            progressSlider = GetComponentInChildren<Slider>(true);

        if (progressRoot == null && progressSlider != null)
            progressRoot = progressSlider.gameObject;

        if (progressSlider != null)
        {
            progressSlider.minValue = 0f;
            progressSlider.maxValue = 1f;
            progressSlider.wholeNumbers = false;
            progressSlider.interactable = false;
            progressSlider.value = 0f;
        }

        SetVisible(false);
    }

    void Update()
    {
        if (targetGate == null || progressSlider == null)
            return;

        bool shouldShow = targetGate.IsHolding;
        progressSlider.value = shouldShow ? targetGate.HoldProgress : 0f;
        SetVisible(shouldShow);
    }

    void SetVisible(bool isVisible)
    {
        if (progressRoot != null && progressRoot != gameObject &&
            progressRoot.activeSelf != isVisible)
        {
            progressRoot.SetActive(isVisible);
        }
    }

    void OnValidate()
    {
        if (targetGate == null)
            targetGate = GetComponentInParent<LobbyGate>();

        if (progressSlider == null)
            progressSlider = GetComponentInChildren<Slider>(true);
    }
}
