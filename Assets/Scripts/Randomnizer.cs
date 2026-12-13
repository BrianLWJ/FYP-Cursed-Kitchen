using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Randomnizer : MonoBehaviour
{
    //public float switchSpeed = 1f;
    //private float switchTimer = 0f;

    //public float timer = 3f;
    //private float currentTimer = 0f;

    //private bool isRandomizing = false;
    //private int currentIndex = 0;

    //[System.Serializable]
    //public struct RandomType
    //{
    //    public int RandomIndex;
    //    public RawImage itemImage;
    //}

    //public List<RandomType> RandomTypes;

    //public void Awake(){
    //    StartRandomnizing();
    //}
    //private void Update()
    //{
    //    if (!isRandomizing || RandomTypes.Count == 0)
    //        return;

    //    currentTimer += Time.deltaTime;
    //    switchTimer += Time.deltaTime;

    //    if (currentTimer >= timer)
    //    {
    //        StopRandomnizing();
    //        return;
    //    }

    //    if (switchTimer >= switchSpeed)
    //    {
    //        switchTimer = 0f;
    //        RandomnizerRotation();
    //    }
    //}

    //private void RandomnizerRotation()
    //{
    //    // Hide all images
    //    foreach (var randomType in RandomTypes)
    //    {
    //        randomType.itemImage.gameObject.SetActive(false);
    //    }

    //    // Show the current image
    //    RandomTypes[currentIndex].itemImage.gameObject.SetActive(true);
    //    /*
    //    // Pick a new random index (avoid showing same image twice in a row)
    //    int randomIndex;
    //    do
    //    {
    //        randomIndex = Random.Range(0, RandomTypes.Count);
    //    } while (RandomTypes.Count > 1 && randomIndex == lastIndex);

    //    lastIndex = randomIndex;*/

    //    // Move to the next image (looping)

    //    currentIndex = (currentIndex + 1) % RandomTypes.Count;
    //}

    //public void StartRandomnizing()
    //{
    //    isRandomizing = true;
    //    currentTimer = 0f;
    //    switchTimer = 0f;
    //    currentIndex = 0;

    //    RandomnizerRotation(); // Show first image immediately
    //}

    //public void StopRandomnizing()
    //{
    //    isRandomizing = false;
    //}
}



