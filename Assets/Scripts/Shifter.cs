using UnityEngine;

public class Shifter : MonoBehaviour
{
    [Tooltip("How far the object travels from its start before turning back.")]
    [SerializeField] float distance = 5f;

    [Tooltip("Movement speed in units per second.")]
    [SerializeField] float speed = 2f;

    [Tooltip("Direction of travel. (0, 1, 0) shifts up and down.")]
    [SerializeField] Vector3 moveAxis = Vector3.up;

    Vector3 startPosition;
    float traveled;

    void Start()
    {
        startPosition = transform.position;
    }

    public void ResetState()
    {
        traveled = 0f;
        transform.position = startPosition;
    }

    void FixedUpdate()
    {
        if (moveAxis.sqrMagnitude < Mathf.Epsilon || distance <= 0f)
        {
            return;
        }

        traveled += speed * Time.fixedDeltaTime;
        float offset = Mathf.PingPong(traveled, distance);
        transform.position = startPosition + moveAxis.normalized * offset;
    }

    public float TravelSpeed
    {
        get { return speed; }
    }

    public Vector3 TravelAxis
    {
        get { return moveAxis.sqrMagnitude < 0.0001f ? Vector3.up : moveAxis.normalized; }
    }

    public float TravelSign
    {
        get
        {
            if (distance <= 0f)
            {
                return 0f;
            }

            return Mathf.Repeat(traveled, distance * 2f) < distance ? 1f : -1f;
        }
    }

    public float DistanceToTurnaround
    {
        get
        {
            if (distance <= 0f)
            {
                return 0f;
            }

            float offset = Mathf.PingPong(traveled, distance);
            return TravelSign > 0f ? Mathf.Max(0f, distance - offset) : offset;
        }
    }
}
