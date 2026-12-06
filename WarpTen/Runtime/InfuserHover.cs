using Core.Utils;
using Ships;
using Ships.Interface.Model.Parts;
using Ships.Interface.Services;
using Ships.Services;
using Tools.Common;
using UnityEngine;
using WorldTracking.Interface.Values;

namespace WarpTen.Runtime
{
    internal static class InfuserHover
    {
        internal static TrackedShipClient FindShip(ShipsClientTracker ships, Camera camera)
        {
            if (camera == null || !ClientScene.PhysicsScene.Raycast(camera.transform.position, camera.transform.forward,
                    out var hit, 2.5f, RaycastMasks.BuildDetectionLayer, QueryTriggerInteraction.Ignore))
                return null;

            foreach (var ship in ships.Ships)
            {
                if (ship.IsShipDestroyed || !ship.IsVisualLoaded || ship.VisualObject == null) continue;
                foreach (var part in ship.StatefulParts)
                    if (part.Settings.id == Content.InfuserId &&
                        ShipPartsTagDetection.ColliderIsPart(hit.collider, new PartContext(ship.Id, part.Id)))
                        return ship;
            }
            return null;
        }
    }
}
