using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    public class ElectricWaterZone : MonoBehaviour
    {
        public bool powered;
        public float damage = 100f;
        public float interval;
        public OfficeSession session;

        float nextTick = -1f;
        readonly List<string> settledIds = new List<string>();

        void Reset()
        {
            Collider collider = GetComponent<Collider>();
            if (collider != null)
                collider.isTrigger = true;
        }

        void OnTriggerStay(Collider other)
        {
            if (!powered)
                return;
            EnemyAgent enemy = other.GetComponentInParent<EnemyAgent>();
            if (enemy == null || enemy.IsDead)
                return;

            if (interval <= 0f)
            {
                if (settledIds.Contains(enemy.instanceId))
                    return;
                settledIds.Add(enemy.instanceId);
                enemy.TakeDamage(damage, this);
                return;
            }

            if (Time.time < nextTick)
                return;
            nextTick = Time.time + interval;
            enemy.TakeDamage(damage, this);
        }

        public void SetPowered(bool value)
        {
            powered = value;
            if (session != null)
                session.Say(value ? "积水区已通电。" : "积水区断电。", 1.8f);
        }

        public void ResetZone()
        {
            powered = false;
            settledIds.Clear();
            nextTick = -1f;
        }
    }
}
