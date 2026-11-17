using UnityEngine;

public class TriggerProjectile : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    private void OnTriggerEnter(Collider other)
    {

        if (other.gameObject.CompareTag("Player"))
        {
            foreach (Transform child in gameObject.transform)
            {
                child.gameObject.SetActive(true);
            }

        }
    }
}
