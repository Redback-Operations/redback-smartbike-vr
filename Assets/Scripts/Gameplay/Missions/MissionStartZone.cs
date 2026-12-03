using UnityEngine;

public class MissionStartZone : MonoBehaviour
{
    [SerializeField] private Mission mission;

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerController>() == null)
            return;

        TryStartMission();
    }

    public void TryStartMission()
    {
        if (mission == null || !mission.isActiveAndEnabled)
            return;

        if (Mission_Activator.ActiveMission != mission)
            return;

        if (!mission.RequiresStartZone || mission.MissionStarted)
            return;

        mission.StartMission();
    }
}