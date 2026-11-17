using UnityEngine;

public class SpeedBoost : MonoBehaviour
{
    [Tooltip("Thrust is multiplied by this while the boost lasts. 1.5 is one and a half times normal thrust.")]
    [SerializeField] float movementMultiplier = 1.5f;

    [Tooltip("How long the boost lasts, in seconds.")]
    [SerializeField] float boostSeconds = 3f;

    void OnTriggerEnter(Collider other)
    {
        TryBoost(other.gameObject);
    }

    void OnCollisionEnter(Collision collision)
    {
        TryBoost(collision.gameObject);
    }

    void TryBoost(GameObject other)
    {
        Movement movement = other.GetComponentInParent<Movement>();
        if (movement == null || !movement.CompareTag("Player"))
        {
            return;
        }

        movement.ApplySpeedBoost(movementMultiplier, boostSeconds);
        gameObject.SetActive(false);
    }
}
