using System.Linq;
using UnityEngine;

public class NPCBikeManager : MonoBehaviour
{
    public RaceBikeMove[] npcBikes;

    public void StartRace()
    {
        // Rebuild references if Fusion scene loading invalidated them.
        if (npcBikes == null || npcBikes.Length == 0 ||
            npcBikes.Any(bike => bike == null))
        {
            npcBikes = FindObjectsOfType<RaceBikeMove>()
                .OrderBy(bike => bike.name)
                .ToArray();

            Debug.Log($"[NPC Manager] Reconnected {npcBikes.Length} NPC bikes.");
        }

        foreach (var npcBike in npcBikes)
        {
            if (npcBike != null)
                npcBike.StartRacing();
        }
    }
}
