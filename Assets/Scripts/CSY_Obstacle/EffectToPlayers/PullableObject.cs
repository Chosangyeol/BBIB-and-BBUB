using UnityEngine;

public class PullableObject : MonoBehaviour
{
    [SerializeField, Min(0f)]
    float pullMultiplier = 1f;

    Rigidbody2D rb;

    public Rigidbody2D Body => rb;
    public float PullMultiplier => pullMultiplier;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }
}
