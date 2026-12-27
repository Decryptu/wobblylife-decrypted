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
        public long? PinnedLocationId { get; private set; }
        public string CachedBanner { get; private set; } = "";
        public bool HasActiveTarget { get; private set; }
        public Vector3 ActiveTargetPos { get; private set; }
        public string ActiveTargetLabel { get; private set; } = "";
        public int ActiveTargetDistance { get; private set; }

        public void PinLocation(long locationId)
        {
            PinnedLocationId = locationId;
            _nextRefreshTime = 0f;
        }

        public void ClearPin()
        {
            PinnedLocationId = null;
            _nextRefreshTime = 0f;
        }

        public void Tick(ApSessionManager session, bool enabled = true)
        {
            if (!enabled || session == null || !session.IsConnected || !ApSaveContext.IsActive)
            {
                CachedBanner = "";
                HasActiveTarget = false;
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
                HasActiveTarget = false;
                return;
            }

            string activeWorld = GameInstance.Instance.GetActiveLoadScene() == LoadScene.Space
                ? "space"
                : "wobbly_island";
            Vector3 playerPos = character.GetPlayerPosition();

            LocationEntry nearest = null;
            Vector3 nearestPos = Vector3.zero;
            float bestDistSq = float.MaxValue;
            bool isPinnedTarget = false;

            bool hasGuidMgr = UnitySingleton<GUIDComponentManager>.InstanceExists;

            // If user pinned a specific check, track it directly until checked or cleared
            if (PinnedLocationId.HasValue)
            {
                if (ApSaveContext.State.CheckedLocationIds.Contains(PinnedLocationId.Value))
                {
                    PinnedLocationId = null;
                }
                else if (session.SlotConfig.LocationsById.TryGetValue(PinnedLocationId.Value, out var pinned)
                    && pinned.World == activeWorld
                    && TryResolvePosition(pinned, hasGuidMgr, out var pPos))
                {
                    nearest = pinned;
                    nearestPos = pPos;
                    bestDistSq = (pPos - playerPos).sqrMagnitude;
                    isPinnedTarget = true;
                }
            }

            if (nearest == null)
            {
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

                    if (!TryResolvePosition(entry, hasGuidMgr, out var targetPos))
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
            }

            if (nearest == null)
            {
                CachedBanner = "";
                HasActiveTarget = false;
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

            HasActiveTarget = true;
            ActiveTargetPos = nearestPos;
            ActiveTargetLabel = nearest.Name;
            ActiveTargetDistance = Mathf.RoundToInt(dist);

            string labelPrefix = isPinnedTarget ? "Pinned Check" : "Nearest Check";
            CachedBanner = $"{labelPrefix}: {nearest.Name} — {ActiveTargetDistance}m {dir}{elev}";
        }

        private static bool TryResolvePosition(LocationEntry entry, bool hasGuidMgr, out Vector3 targetPos)
        {
            if (entry.HasPosition && entry.Position.sqrMagnitude > 0.01f)
            {
                targetPos = entry.Position;
                return true;
            }
            if (hasGuidMgr && entry.Kind == "present" && Guid.TryParse(entry.Guid, out var pGuid))
            {
                var comp = UnitySingleton<GUIDComponentManager>.Instance.GetFirstGUIDComponent(pGuid);
                if (comp != null)
                {
                    targetPos = comp.transform.position;
                    return true;
                }
            }
            targetPos = Vector3.zero;
            return false;
        }
    }
}
