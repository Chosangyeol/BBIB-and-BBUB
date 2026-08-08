using UnityEngine;
using UnityEngine.Serialization;

public class Door : MonoBehaviour
{
    [SerializeField] bool isOpen;
    [SerializeField] GameObject door1;
    [SerializeField] GameObject door2;

    [Header("Open Position Offset")]
    [Tooltip("Door 오브젝트의 시작 로컬 좌표를 기준으로 한 열린 위치입니다.")]
    [SerializeField] Vector3 door1OpenOffset = Vector3.left;
    [SerializeField] Vector3 door2OpenOffset = Vector3.right;

    [Header("Movement")]
    [FormerlySerializedAs("OpenSpeed")]
    [SerializeField, Min(0f)] float openSpeed = 2f;
    [SerializeField, Min(0f)] float closeSpeed = 2f;

    Vector3 door1ClosedPosition;
    Vector3 door2ClosedPosition;

    void Awake()
    {
        if (door1 != null)
            door1ClosedPosition = door1.transform.localPosition;

        if (door2 != null)
            door2ClosedPosition = door2.transform.localPosition;
    }

    void Update()
    {
        float speed = isOpen ? openSpeed : closeSpeed;

        MoveDoor(
            door1,
            isOpen ? door1ClosedPosition + door1OpenOffset : door1ClosedPosition,
            speed
        );

        MoveDoor(
            door2,
            isOpen ? door2ClosedPosition + door2OpenOffset : door2ClosedPosition,
            speed
        );
    }

    public void OpenDoor()
    {
        isOpen = true;
    }

    public void CloseDoor()
    {
        isOpen = false;
    }

    static void MoveDoor(GameObject door, Vector3 targetPosition, float speed)
    {
        if (door == null)
            return;

        door.transform.localPosition = Vector3.MoveTowards(
            door.transform.localPosition,
            targetPosition,
            speed * Time.deltaTime
        );
    }
}
