using UnityEngine;

/// <summary>
/// 시각 오브젝트를 일정한 속도로 회전시킵니다.
/// 물리 Collider와 분리된 자식 Visual 오브젝트에 부착하는 것을 권장합니다.
/// </summary>
public class ObstacleRotate : MonoBehaviour
{
    [SerializeField] float rotationSpeed = 90f;
    [SerializeField] bool clockwise = true;

    public float RotationSpeed
    {
        get => rotationSpeed;
        set => rotationSpeed = Mathf.Max(0f, value);
    }

    void Update()
    {
        float direction = clockwise ? -1f : 1f;
        float rotationAmount = rotationSpeed * direction * Time.deltaTime;
        transform.Rotate(0f, 0f, rotationAmount, Space.Self);
    }

    void OnValidate()
    {
        rotationSpeed = Mathf.Max(0f, rotationSpeed);
    }
}
