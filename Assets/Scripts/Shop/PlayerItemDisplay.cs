using UnityEngine;
using UnityEngine.Serialization;

public class PlayerItemDisplay : MonoBehaviour
{
    public string itemName;
    [FormerlySerializedAs("applePrefab")] public GameObject itemPrefab;
    public Transform spawnPoint;
    void Start()
    {
        // Validate the inventory item identifier before querying the inventory
        if (string.IsNullOrWhiteSpace(itemName))
        {
            Debug.LogWarning(
                "PlayerItemDisplay: Item Name is not assigned. " +
                "Inventory items cannot be displayed.",
                this);
            return;
        }
        // Ensure a prefab has been assigned before instantiating items
        if (itemPrefab == null)
        {
            Debug.LogWarning(
                "PlayerItemDisplay: Item Prefab is not assigned. " +
                "Inventory items cannot be spawned.",
                this);
            return;
        }

        // Ensure a valid spawn location has been assigned
        if (spawnPoint == null)
        {
            Debug.LogWarning(
                "PlayerItemDisplay: Spawn Point is not assigned. " +
                "Inventory items cannot be spawned.",
                this);
            return;
        }

        var inventory = new PlayerInventory();
        for (int i = 0; i < inventory.GetItemCount(itemName); i++)
        {
            Instantiate(itemPrefab, spawnPoint.position, Quaternion.identity);
        }
    }
}
