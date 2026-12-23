using UnityEngine;

public struct TeleportEvent : IEvent
{
    public string targetScene;
}
public class TeleportEffect : MonoBehaviour
{
    // Target scene to teleport to
    private string targetScene;
    // Start is called before the first frame update
    void Start()
    {
        // Destroy if spawned on Bikes object
        if(transform.parent.gameObject.name == "Bikes")
        {
            Destroy(gameObject);
        }
        Debug.Log("Parent gameObject name: " + transform.parent.gameObject.name);

        // Destroy if TeleportEffect is already present 
        if (transform.parent.gameObject.GetComponentsInChildren<TeleportEffect>().Length > 1)
        {
            Destroy(gameObject);
        }

        // The prefab uses an Animator instead of the legacy Animation component
        // The Animator automatically plays TeleportAnim,
        // which calls Teleport() through an animation event
        Animator teleportAnimator = GetComponent<Animator>();

        // Validate the Animator and its controller to report missing
        // components without throwing reference exceptions
        if (teleportAnimator == null)
        {
            Debug.LogWarning(
                "TeleportEffect: Animator component is missing. Teleportation may not complete.",
                this);
        }
        else if (teleportAnimator.runtimeAnimatorController == null)
        {
            Debug.LogWarning(
                "TeleportEffect: Animator Controller is not assigned. Teleportation may not complete.",
                this);
        }
    }

    // Set target scene with passed string
    public void SetScene (string scene)
    {
        targetScene = scene;
    }

    // Trigger teleportation and load new scene
    void Teleport ()
    {
        EventBus<TeleportEvent>.Raise(new TeleportEvent{targetScene = targetScene});
    }
}
