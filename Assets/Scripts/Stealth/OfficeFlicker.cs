using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    public class OfficeFlicker : MonoBehaviour
    {
        public Light[] lights;
        public OfficeSession session;
        bool played;
        float timer = -1f;

        void Update()
        {
            if (!played && session != null && session.player != null
                && session.player.transform.position.x > -2f
                && session.player.transform.position.z < 3f)
            {
                played = true;
                timer = 0f;
            }

            if (timer < 0f)
                return;
            timer += Time.deltaTime;
            float intensity = timer < 1.15f ? (Mathf.Sin(timer * 46f) > 0f ? 1.35f : 0.04f) : 1.05f;
            if (lights == null)
                return;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null)
                    lights[i].intensity = intensity;
            }
        }

        public void ResetFlicker()
        {
            played = false;
            timer = -1f;
            if (lights == null)
                return;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null)
                    lights[i].intensity = 1.05f;
            }
        }
    }
}
