using System.Collections.Generic;
using Teran;
using UnityEngine;

namespace LostCastleDebug
{
    /// <summary>钢甲：恶灵溢出。每个恶灵铠甲独立计时，只伤害玩家阵营单位。</summary>
    internal static class SteelOverflow
    {
        private const int ExplosionCount = 8;
        private const float RingRadius = 2f;
        private const float HitRadius = 2.2f;
        private static readonly Dictionary<int, float> nextCasts = new Dictionary<int, float>();
        private static readonly HashSet<int> seen = new HashSet<int>();
        private static readonly List<int> stale = new List<int>();
        private static float nextScanAt;

        internal static float Interval
        {
            get { return IntervalForLevel(LunaticMode.SteelOverflowLevel); }
        }

        internal static float IntervalForLevel(int level)
        {
            if (level <= 1) return 6f;
            if (level == 2) return 4.5f;
            if (level == 3) return 3f;
            if (level == 4) return 2f;
            return 1.5f;
        }

        internal static float DamageMult
        {
            get { return 0.5f + 0.25f * LunaticMode.SteelOverflowLevel; }
        }

        internal static void Tick()
        {
            if (!LunaticMode.Enabled || LunaticMode.SteelOverflowLevel <= 0)
            {
                if (nextCasts.Count > 0)
                {
                    nextCasts.Clear();
                }
                return;
            }
            if (Time.time < nextScanAt)
            {
                return;
            }
            nextScanAt = Time.time + 0.2f;
            Monster[] monsters = Object.FindObjectsOfType<Monster>();
            seen.Clear();
            for (int i = 0; i < monsters.Length; i++)
            {
                Monster monster = monsters[i];
                if (monster == null || !monster.IsAlive || !LunaticMode.IsDemonArmor(monster))
                {
                    continue;
                }
                int id = monster.GetInstanceID();
                seen.Add(id);
                float next;
                if (!nextCasts.TryGetValue(id, out next))
                {
                    nextCasts[id] = Time.time + 1.5f;
                    continue;
                }
                if (Time.time >= next)
                {
                    Blast(monster);
                    nextCasts[id] = Time.time + Interval;
                }
            }

            stale.Clear();
            foreach (KeyValuePair<int, float> pair in nextCasts)
            {
                if (!seen.Contains(pair.Key))
                {
                    stale.Add(pair.Key);
                }
            }
            for (int i = 0; i < stale.Count; i++)
            {
                nextCasts.Remove(stale[i]);
            }
        }

        private static void Blast(Monster monster)
        {
            try
            {
                Vector3 center = monster.transform.position;
                int damage = Mathf.Max(1, Mathf.RoundToInt(monster.propertiesInspector.attack * DamageMult));
                Creature.TeamType playerTeam = Creature.TeamType.Team_1;
                Creature[] creatures = Object.FindObjectsOfType<Creature>();
                for (int i = 0; i < creatures.Length; i++)
                {
                    if (creatures[i] is HeroBase && creatures[i].IsAlive)
                    {
                        playerTeam = creatures[i].MyTeamType;
                        break;
                    }
                }

                int hits = 0;
                for (int i = 0; i < ExplosionCount; i++)
                {
                    float angle = (float)i / ExplosionCount * Mathf.PI * 2f;
                    Vector3 point = center + new Vector3(Mathf.Cos(angle) * RingRadius,
                        Mathf.Sin(angle) * RingRadius * 0.55f, 0f);
                    SpawnEffect(point);
                    hits += DamageAt(monster, creatures, playerTeam, point, damage);
                }
                SingleLog.Log.LogInfo("[STEEL] overflow caster=" + monster.name + " explosions=" + ExplosionCount
                    + " damage=" + damage + " hits=" + hits + " interval=" + Interval.ToString("0.0"));
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[STEEL] overflow failed: " + ex.Message);
            }
        }

        private static void SpawnEffect(Vector3 point)
        {
            DDSystem dd = DDSystem.Instance;
            if (dd == null || dd.effectsMgr == null)
            {
                return;
            }
            try
            {
                GameObject effect = dd.effectsMgr.getEffectByName("demon_power_explode");
                if (effect != null)
                {
                    effect.transform.position = point;
                    NeutralizeNativeDamage(effect);
                }
            }
            catch (System.Exception ex)
            {
                SingleLog.Log.LogWarning("[STEEL] overflow effect failed; damage continues: " + ex.Message);
            }
        }

        private static int DamageAt(Monster monster, Creature[] creatures,
            Creature.TeamType playerTeam, Vector3 center, int damage)
        {
            int hits = 0;
            for (int i = 0; i < creatures.Length; i++)
            {
                Creature creature = creatures[i];
                if (creature == null || !creature.IsAlive || creature.MyTeamType != playerTeam)
                {
                    continue;
                }
                Vector3 offset = creature.transform.position - center;
                if (offset.x * offset.x + offset.y * offset.y > HitRadius * HitRadius)
                {
                    continue;
                }
                AttackInfo info = new AttackInfo();
                info.origin_damage = damage;
                info.hard_value = 0;
                info.isCritial = false;
                info.attacker = monster.transform;
                info.injurer = creature.transform;
                info.attack_dir = offset.x >= 0f ? DIR.RIGHT : DIR.LEFT;
                info.action_name = "SteelOverflow";
                info.isCanBeAttacked = true;
                if (creature.BeAttacked(info, 0f, true) > 0)
                {
                    hits++;
                }
            }
            return hits;
        }

        private static void NeutralizeNativeDamage(GameObject effect)
        {
            DamageInfo[] damages = effect.GetComponentsInChildren<DamageInfo>(true);
            for (int i = 0; i < damages.Length; i++)
            {
                damages[i].damage = 0;
                damages[i].gameObject.SetActive(false);
            }
        }
    }
}
