using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    public class OfficeDoor : MonoBehaviour
    {
        public bool locked = true;
        public Collider[] blockers;
        public Renderer[] visuals;

        public bool IsLocked => locked;

        public void Unlock()
        {
            locked = false;
            SetBlocked(false);
        }

        public void ResetDoor()
        {
            locked = true;
            SetBlocked(true);
        }

        void SetBlocked(bool blocked)
        {
            if (blockers != null)
            {
                for (int i = 0; i < blockers.Length; i++)
                {
                    if (blockers[i] != null)
                        blockers[i].enabled = blocked;
                }
            }

            if (visuals != null)
            {
                for (int i = 0; i < visuals.Length; i++)
                {
                    if (visuals[i] != null)
                        visuals[i].enabled = blocked;
                }
            }
        }
    }
}
