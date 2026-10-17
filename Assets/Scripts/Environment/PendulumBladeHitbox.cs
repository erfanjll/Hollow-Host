using UnityEngine;

namespace HollowHost.Environment
{
    /// <summary>
    /// Attach this component to the blade collider child object of a pendulum trap.
    /// It forwards Trigger 2D events to the parent PendulumTrap component.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class PendulumBladeHitbox : MonoBehaviour
    {
        [Tooltip("Reference to the parent PendulumTrap. If not assigned, will find in parent hierarchy.")]
        [SerializeField] private PendulumTrap parentTrap;

        private void Awake()
        {
            if (parentTrap == null)
            {
                parentTrap = GetComponentInParent<PendulumTrap>();
            }
        }

        public void SetParentTrap(PendulumTrap trap)
        {
            parentTrap = trap;
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            if (parentTrap != null)
            {
                parentTrap.HandleBladeTrigger(collision);
            }
        }

        private void OnTriggerStay2D(Collider2D collision)
        {
            if (parentTrap != null)
            {
                parentTrap.HandleBladeTrigger(collision);
            }
        }
    }
}
