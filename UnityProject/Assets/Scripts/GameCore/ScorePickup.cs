using UnityEngine;

namespace GameCore
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ScorePickup : MonoBehaviour
    {
        private BoxCollider2D pickupCollider;

        private void Awake()
        {
            pickupCollider = GetComponent<BoxCollider2D>();
        }

        public bool TryCollect(Collider2D hit)
        {
            if (!isActiveAndEnabled || !pickupCollider || hit != pickupCollider || !pickupCollider.enabled || !pickupCollider.isTrigger)
                return false;

            Retire();
            return true;
        }

        public void Retire()
        {
            if (pickupCollider)
                pickupCollider.enabled = false;
        }
    }
}
