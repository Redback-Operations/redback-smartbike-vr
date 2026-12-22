
using System.Collections.Generic;
using UnityEngine;

public class NPCBikeManager : MonoBehaviour
{
    public static NPCBikeManager Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private readonly List<RaceBikeMove> npcBikes =
        new List<RaceBikeMove>();

    public void RegisterBike(RaceBikeMove bike)
    {
        if (bike != null && !npcBikes.Contains(bike))
            npcBikes.Add(bike);
    }

    public void UnregisterBike(RaceBikeMove bike)
    {
        npcBikes.Remove(bike);
    }

    public void StartRace()
    {
        foreach (var bike in npcBikes)
        {
            if (bike != null)
                bike.StartRacing();
        }
    }
}