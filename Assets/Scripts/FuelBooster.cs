using UnityEngine;

public class FuelBooster : MonoBehaviour
{
    [Tooltip("Fuel added to the ship when the rocket passes through this pickup.")]
    [SerializeField] float fuelPerPickup = 0.25f;

    void OnTriggerEnter(Collider other)
    {
        Movement movement = other.GetComponentInParent<Movement>();
        ShipHud hud = other.GetComponentInParent<ShipHud>();
        if (movement == null || hud == null || !movement.CompareTag("Player"))
        {
            return;
        }

        hud.AddFuel(fuelPerPickup);
        gameObject.SetActive(false);
    }
}
