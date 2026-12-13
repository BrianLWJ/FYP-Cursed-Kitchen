using UnityEngine;
using Photon.Pun;

public class HorrorToCookingCrateTransfer : MonoBehaviour
{
    [Header("Container Ids")]
    [Tooltip("Id of the crate/inventory that collected items in the Horror scene.")]
    [SerializeField] private string horrorCrateId = "HorrorCrate_Loot";

    [Tooltip("Id of the Cooking crate that should receive the collected items.")]
    [SerializeField] private string cookingCrateId = "Crate_HorrorLoot";

    private void Start()
    {
        // Only master should perform the transfer in multiplayer
        if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
            return;

        InventoryContainer horrorCrate = InventoryContainer.Get(horrorCrateId);
        InventoryContainer cookingCrate = InventoryContainer.Get(cookingCrateId);

        if (horrorCrate == null)
        {
            Debug.LogWarning($"[HorrorToCookingCrateTransfer] No horror crate container with id '{horrorCrateId}' found.");
            return;
        }

        if (cookingCrate == null)
        {
            Debug.LogWarning($"[HorrorToCookingCrateTransfer] No cooking crate container with id '{cookingCrateId}' found.");
            return;
        }

        if (horrorCrate.IsEmpty)
        {
            Debug.Log("[HorrorToCookingCrateTransfer] Horror crate is empty, nothing to transfer.");
            return;
        }

        Debug.Log($"[HorrorToCookingCrateTransfer] Transferring all from '{horrorCrateId}' to '{cookingCrateId}'.");

        // Move everything into the Cooking loot crate
        horrorCrate.TransferAllTo(cookingCrate);

        // Optionally clear the horror crate afterwards
        // horrorCrate.ClearLocal();
    }
}
