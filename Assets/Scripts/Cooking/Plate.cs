using Photon.Pun;   // ADD
using System.Collections.Generic;
using UnityEngine;

public class Plate : MonoBehaviour
{
    [Header("Stack Settings")]
    public Transform snapPoint;
    public float stackHeightOffset = 0.05f;

    private HashSet<GameObject> currentObjects = new HashSet<GameObject>();

    private void OnTriggerEnter(Collider other)
    {
        FoodSOHolder holder = other.GetComponent<FoodSOHolder>();
        if (holder == null) return;

        if (currentObjects.Contains(other.gameObject)) return;

        currentObjects.Add(other.gameObject);

        Snap(other.gameObject);

        // Only master decides recipe combination to avoid double results.
        if (PhotonNetwork.IsMasterClient)
        {
            CheckPlate();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!currentObjects.Contains(other.gameObject)) return;

        currentObjects.Remove(other.gameObject);

        // Optionally, master could re-check here.
        // if (PhotonNetwork.IsMasterClient) CheckPlate();
    }

    private void Snap(GameObject obj)
    {
        int index = currentObjects.Count - 1;

        Vector3 newPos = snapPoint.position + new Vector3(0, index * stackHeightOffset, 0);

        obj.transform.position = newPos;
        obj.transform.rotation = snapPoint.rotation;

        Rigidbody rb = obj.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
    }

    private void CheckPlate()
    {
        // Only master should call this
        if (!PhotonNetwork.IsMasterClient) return;

        List<GameObject> orderedObjects = new List<GameObject>(currentObjects);

        orderedObjects.Sort((a, b) =>
            a.transform.position.y.CompareTo(b.transform.position.y));

        List<FoodSO> foods = new List<FoodSO>();

        foreach (var obj in orderedObjects)
        {
            FoodSOHolder holder = obj.GetComponent<FoodSOHolder>();
            if (holder != null)
            {
                foods.Add(holder.foodData);
            }
        }

        Debug.Log("Current objects count: " + currentObjects.Count);

        string log = "Plate contains: ";
        foreach (var f in foods)
        {
            log += f.name + " ";
        }
        Debug.Log(log);

        //// Use your existing recipe source: GameManager or FoodRecipeManager
        //foreach (var recipe in GameManager.Instance.recipeSODatabase)
        //{
        //    if (recipe.IsMatchOrdered(foods.ToArray()))
        //    {
        //        Debug.Log("Plated: " + recipe.name);

        //        // Spawn result via Photon so all clients see it
        //        Vector3 spawnPos = snapPoint.position + new Vector3(0, stackHeightOffset * currentObjects.Count, 0);
        //        Quaternion spawnRot = snapPoint.rotation;

        //        GameObject newFood;

        //        // If combinationResultGameObject is registered prefab name:
        //        // newFood = PhotonNetwork.Instantiate(recipe.combinationResultGameObject.name, spawnPos, spawnRot);
        //        // If not, you may need a PhotonResources path or manually ensure it works.
        //        // For now, fallback to local Instantiate, but you *should* use PhotonNetwork.Instantiate in real co-op:
        //        if (PhotonNetwork.IsConnected)
        //        {
        //            newFood = PhotonNetwork.Instantiate(recipe.combinationResultGameObject.name, spawnPos, spawnRot);
        //        }
        //        else
        //        {
        //            newFood = Instantiate(recipe.combinationResultGameObject, spawnPos, spawnRot);
        //        }

        //        FoodRecipeHolder recipeHolder = newFood.GetComponent<FoodRecipeHolder>();
        //        if (recipeHolder != null)
        //        {
        //            recipeHolder.recipeFoodData = recipe;
        //        }

        //        // Destroy the ingredient objects network-wide if they are Photon objects
        //        ClearPlateNetworked();
        //        return;
        //    }
        //}

        Debug.Log("No matching recipe");
    }

    private void ClearPlateNetworked()
    {
        foreach (var obj in currentObjects)
        {
            if (obj == null) continue;

            PhotonView pv = obj.GetComponent<PhotonView>();
            if (pv != null && PhotonNetwork.IsConnected)
            {
                PhotonNetwork.Destroy(obj);
            }
            else
            {
                Destroy(obj);
            }
        }

        currentObjects.Clear();
    }
}
