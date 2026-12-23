using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PickupObjective : MonoBehaviour
{

    public bool DeliverObjActive = false;

    //public variables
    public GameObject Trigger;
    public GameObject ObjectiveLocationUI;
    public GameObject ObjText;
    public GameObject EndTrigger;
    //bool to determine whether the mission has started
    public bool MissionStarted { get; private set; } = false;

    
    

    // Start is called before the first frame update
    void Start()
    {
        // Validate references before accessing them to prevent
        // reference exceptions caused by unassigned Inspector fields

        // hide text and location
        if (ObjText != null)
        {
            ObjText.SetActive(false);

            // Check that the assigned GameObject contains a Text component
            if (ObjText.GetComponent<Text>() == null)
            {
                Debug.LogWarning(
                    "PickupObjective: ObjText is missing a Text component.",
                    this);
            }
        }
        else
        {
            Debug.LogWarning(
                "PickupObjective: ObjText is not assigned. Objective text will not be displayed.",
                this);
        }

        if (EndTrigger != null)
        {
            EndTrigger.SetActive(false);
        }
        else
        {
            Debug.LogWarning(
                "PickupObjective: EndTrigger is not assigned. The delivery objective cannot be completed normally.",
                this);
        }

        if (ObjectiveLocationUI != null)
        {
            ObjectiveLocationUI.SetActive(false);
        }
        else
        {
            Debug.LogWarning(
                "PickupObjective: ObjectiveLocationUI is not assigned. The objective waypoint will not be displayed.",
                this);
        }

        if (Trigger == null)
        {
            Debug.LogWarning(
                "PickupObjective: Trigger is not assigned. The starting trigger cannot be deactivated.",
                this);
        }
    }


    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("touching something");
        //if player collides with this item
        if(other.CompareTag("Player"))
        {
            Debug.Log("touching player");
            //begin mission objective
            StartCoroutine(missionObjective());
        }
    }

    private IEnumerator missionObjective()
    {
        Debug.Log("Starting Mission");
        //start the mission objective
        MissionStarted = true;

        // Check both the GameObject and its Text component before updating the objective text
        if (ObjText != null)
        {
            Text objectiveText = ObjText.GetComponent<Text>();

            if (objectiveText != null)
            {
                objectiveText.text = "New Objective, Deliver item to X";
            }

            ObjText.SetActive(true);
        }

        DeliverObjActive = true;

        //activate waypoint
        // Skip missing references so that the remaining
        // mission logic can continue without an exception
        if (ObjectiveLocationUI != null)
        {
            ObjectiveLocationUI.SetActive(true);
        }

        if (EndTrigger != null)
        {
            EndTrigger.SetActive(true);
        }

        yield return new WaitForSeconds(1f);

        //ensure that this quest cannot be activated again
        // Recheck the reference after the coroutine delay
        if (Trigger != null)
        {
            Trigger.SetActive(false);
        }
    }
}
