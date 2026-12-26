using System;
using UnityEngine;

namespace WobblyLifeDecrypted.Core
{
    /// <summary>
    /// Computes the nearest unchecked location (static job/house coordinates or live loaded presents)
    /// relative to the local player for the in-game Compass HUD.
    /// </summary>
    public sealed class CheckCompassService
    {
        private static readonly string[] Cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        private float _nextRefreshTime;
        public string CachedBanner { get; private set; } = "";

        public void Tick(ApSessionManager session)
        {
            if (session == null || !session.IsConnected || !ApSaveContext.IsActive)
            {
                CachedBanner = "";
                return;
            }

            if (Time.unscaledTime < _nextRefreshTime)
            {
                return;
            }
            _nextRefreshTime = Time.unscaledTime + 0.5f;

            if (!ItemGrantService.IsGameplayReady(out _, out var character))
            {
                CachedBanner = "";
                return;
            }

            string activeWorld = GameInstance.Instance.GetActiveLoadScene() == LoadScene.Space
                ? "space"
                : "wobbly_island";
            Vector3 playerPos = character.transform.position;

            LocationEntry nearest = null;
            Vector3 nearestPos = Vector3.zero;
            float bestDistSq = float.MaxValue;

            bool hasGuidMgr = UnitySingleton<GUIDComponentManager>.InstanceExists;

            foreach (var entry in session.SlotConfig.LocationsById.Values)
            {
                if (entry.World != activeWorld)
                {
                    continue;
                }
                if (ApSaveContext.State.CheckedLocationIds.Contains(entry.LocationId))
                {
                    continue;
                }

                Vector3 targetPos;
                if (entry.HasPosition)
                {
                    targetPos = entry.Position;
                }
                else if (hasGuidMgr && entry.Kind == "present" && Guid.TryParse(entry.Guid, out var pGuid))
                {
                    var comp = UnitySingleton<GUIDComponentManager>.Instance.GetFirstGUIDComponent(pGuid);
                    if (comp == null)
                    {
                        continue;
                    }
                    targetPos = comp.transform.position;
                }
                else
                {
                    continue;
                }

                float dSq = (targetPos - playerPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = entry;
                    nearestPos = targetPos;
                }
            }

            if (nearest == null)
            {
                CachedBanner = "";
                return;
            }

            Vector3 delta = nearestPos - playerPos;
            float dist = Mathf.Sqrt(bestDistSq);
            float angle = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            int idx = Mathf.RoundToInt(angle / 45f) % 8;
            string dir = Cardinals[idx];

            string elev = "";
            if (Mathf.Abs(delta.y) >= 8f)
            {
                elev = delta.y > 0f ? $" (+{Mathf.RoundToInt(delta.y)}m up)" : $" ({Mathf.RoundToInt(delta.y)}m down)";
            }

            CachedBanner = $"Nearest Check: {nearest.Name} — {Mathf.RoundToInt(dist)}m {dir}{elev}";
        }
    }
}
