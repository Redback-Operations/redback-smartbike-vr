using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CompleteObjective : MonoBehaviour
{

    public GameObject StartTrigger;
    public GameObject EndTrigger;
    public GameObject ObjectiveLocationUI;
    public GameObject ObjText;


    private PickupObjective pickupObjective;
    private bool MissionStarted;

    void Start()
    {

    }

    //ensure that the current state of MissionStarted bool is collected once collision occurs
    private void Awake()
    {
        //pickupObjective = GameObject.Find("EndObjective").GetComponent<PickupObjective>();//for finding the current state of the bool MissionStarted

        // Validate the start trigger and its PickupObjective component
        if (StartTrigger != null)
        {
            pickupObjective = StartTrigger.GetComponent<PickupObjective>();

            if (pickupObjective == null)
            {
                Debug.LogWarning(
                    "CompleteObjective: StartTrigger does not contain a PickupObjective component. " +
                    "The mission cannot be completed.",
                    this);
            }
        }
        else
        {
            Debug.LogWarning(
                "CompleteObjective: StartTrigger is not assigned. " +
                "The mission cannot be completed.",
                this);
        }

        // Validate the objective text and its Text component
        if (ObjText == null)
        {
            Debug.LogWarning(
                "CompleteObjective: ObjText is not assigned. " +
                "Objective completion text will not be displayed.",
                this);
        }
        else if (ObjText.GetComponent<Text>() == null)
        {
            Debug.LogWarning(
                "CompleteObjective: ObjText does not contain a Text component. " +
                "Objective completion text cannot be updated.",
                this);
        }

        // Validate the objective waypoint
        if (ObjectiveLocationUI == null)
        {
            Debug.LogWarning(
                "CompleteObjective: ObjectiveLocationUI is not assigned. " +
                "The objective waypoint cannot be deactivated.",
                this);
        }

        // Validate the end trigger
        if (EndTrigger == null)
        {
            Debug.LogWarning(
                "CompleteObjective: EndTrigger is not assigned. " +
                "The end trigger cannot be deactivated.",
                this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("touching something");
        //Debug.Log(Trigger.name);
        //Debug.Log(pickupObjective.MissionStarted);

        //check if player had already started the mission
        if (other.CompareTag("Player") && pickupObjective != null && pickupObjective.MissionStarted)
        {
            //complete mission
            Debug.Log("Mission Complete");
            StartCoroutine(ObjectiveComplete());
        }
    }

    private IEnumerator ObjectiveComplete()
    {
        // Update the objective text if the required references exist
        if (ObjText != null)
        {
            Text objectiveText = ObjText.GetComponent<Text>();

            if (objectiveText != null)
            {
                objectiveText.text = "Objective Complete";
                ObjText.SetActive(true);
            }
        }

        //deactivate waypoint
        if (ObjectiveLocationUI != null)
        {
            ObjectiveLocationUI.SetActive(false);
        }

        yield return new WaitForSeconds(1f);

        //ensure that it cannot be activated again
        if (EndTrigger != null)
        {
            EndTrigger.SetActive(false);
        }
    }
}
