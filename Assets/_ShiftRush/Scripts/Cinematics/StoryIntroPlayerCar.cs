using ShiftRush.Core;
using UnityEngine;

namespace ShiftRush.Cinematics
{
    /// <summary>
    /// Puts the player's own car in the opening film. In Play mode it hides the picture car's body, drops in the car
    /// the player drives (with their fitted parts), and moves the wheels, exhaust flames, smoke, headlights and focus
    /// marks to fit it. In the editor the picture car stays, so editing the film is unchanged.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class StoryIntroPlayerCar : MonoBehaviour
    {
        [Tooltip("The picture car's own body, hidden when the player's car is used.")]
        public GameObject pictureBody;
        public StoryIntroDemo demo;
        [Tooltip("Off = always film the picture car.")]
        public bool usePlayerCar = true;
        [Tooltip("World height of the garage floor. The tyres are set on it, pressed in a few millimetres so they read planted.")]
        public float floorY = 0f;
        [Tooltip("How far the tyres press into the floor, in metres.")]
        public float tyreSquash = .006f;

        void Awake()
        {
            if (!usePlayerCar || pictureBody == null) return;
            var car = RaceSession.Car;
            if (car == null) return;
            var source = car.showroomPrefab != null ? car.showroomPrefab : car.prefab;
            if (source == null || source.name == pictureBody.name) return;

            // Old body's footprint, in the car root's space.
            var oldB = LocalBounds(pictureBody);

            var holder = new GameObject("Player car - " + car.displayName);
            holder.SetActive(false); // no scripts wake before they are stripped
            holder.transform.SetParent(transform, false);
            var model = Instantiate(source, holder.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            if (car.showroomPrefab == null) ShiftRush.UI.Showroom.Strip(model);
            holder.SetActive(true);
            Vehicles.CarLoadout.ApplyFitted(model, car, false);

            var newB = LocalBounds(model);
            // Stand it on its tyres, on the real floor.
            float oldGround = transform.InverseTransformPoint(new Vector3(0f, floorY - tyreSquash, 0f)).y;
            float newGround = TyreBottom(model.transform, newB.min.y);
            model.transform.localPosition += new Vector3(oldB.center.x - newB.center.x, oldGround - newGround, oldB.center.z - newB.center.z);
            newB = LocalBounds(model);
            pictureBody.SetActive(false);

            // Nose and tail pieces follow the new length, side pieces the new width.
            float dRear = newB.min.z - oldB.min.z, dFront = newB.max.z - oldB.max.z;
            float wide = newB.extents.x / Mathf.Max(.1f, oldB.extents.x);
            var move = new System.Collections.Generic.List<Transform>();
            var fx = transform.Find("Car FX");
            if (fx != null) foreach (Transform t in fx) move.Add(t);
            foreach (Transform t in transform) if (t.name.StartsWith("Focus")) move.Add(t);
            foreach (var t in move)
            {
                var p = t.localPosition;
                p.x *= wide;
                p.z += p.z < 0f ? dRear : dFront;
                t.localPosition = p;
            }

            if (demo != null)
            {
                var wheels = FindWheels(model.transform, out float radius);
                if (wheels != null) demo.UseWheels(Hubs(wheels, out radius), radius);
            }
        }

        Bounds LocalBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = new Bounds();
            bool any = false;
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
                foreach (var c in Corners(r.bounds))
                {
                    var l = transform.InverseTransformPoint(c);
                    if (!any) { b = new Bounds(l, Vector3.zero); any = true; } else b.Encapsulate(l);
                }
            }
            return b;
        }

        /// <summary>Lowest tyre point in the root's space. A turned wheel's box hangs below the tyre, so use the disc.</summary>
        float TyreBottom(Transform model, float fallback)
        {
            float low = float.MaxValue;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.name.ToLowerInvariant();
                bool wheel = false;
                for (var p = r.transform; p != null && p != model; p = p.parent)
                {
                    string pn = p.name.ToLowerInvariant();
                    if (pn.Contains("wheel") || pn.Contains("tyre") || pn.Contains("tire")) { wheel = true; break; }
                }
                var mf = r.GetComponent<MeshFilter>();
                if (!wheel || mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var size = Vector3.Scale(mb.size, r.transform.lossyScale);
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                int axle = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
                float radius = .25f * (size.x + size.y + size.z - size[axle]);
                float centre = transform.InverseTransformPoint(r.transform.TransformPoint(mb.center)).y;
                low = Mathf.Min(low, centre - radius);
            }
            return low == float.MaxValue ? fallback : low;
        }

        static Vector3[] Corners(Bounds b)
        {
            var c = new Vector3[8];
            for (int i = 0; i < 8; i++)
                c[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            return c;
        }

        /// <summary>
        /// Model wheels rarely pivot at the tyre's true centre, so spinning them makes the tyre wobble, float and sink.
        /// Each wheel goes under a new hub placed at the centre of its tyre disc, and the hub is what spins.
        /// </summary>
        Transform[] Hubs(Transform[] wheels, out float radius)
        {
            var hubs = new Transform[wheels.Length];
            radius = 0f;
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                Vector3 centre = w.position; float r = 0f;
                foreach (var mr in w.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mb = mf.sharedMesh.bounds;
                    var size = Vector3.Scale(mb.size, mr.transform.lossyScale);
                    size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                    int axle = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
                    float disc = .25f * (size.x + size.y + size.z - size[axle]);
                    if (disc > r) { r = disc; centre = mr.transform.TransformPoint(mb.center); } // the tyre is the biggest disc
                }
                var hub = new GameObject(w.name + " hub").transform;
                hub.SetParent(w.parent, false);
                hub.SetPositionAndRotation(centre, transform.rotation); // spins round the car's axle line
                w.SetParent(hub, true);
                hubs[i] = hub;
                radius += r;
            }
            radius = Mathf.Max(.2f, radius / wheels.Length);
            return hubs;
        }

        /// <summary>The four wheel transforms, one per corner, picked by name and position.</summary>
        Transform[] FindWheels(Transform model, out float radius)
        {
            radius = .35f;
            Transform[] best = new Transform[4];
            float[] score = { -1f, -1f, -1f, -1f };
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (!(n.Contains("wheel") || n.Contains("tyre") || n.Contains("tire"))) continue;
                if (n.Contains("collider") || n.Contains("steer") || n.Contains("brake") || n.Contains("caliper")) continue;
                var r = t.GetComponentInChildren<Renderer>();
                if (r == null) continue;
                var l = transform.InverseTransformPoint(r.bounds.center);
                int i = (l.z > 0f ? 0 : 2) + (l.x < 0f ? 0 : 1);
                // Prefer the highest transform that still holds a single wheel (it carries the rim and tyre together).
                float s = 1f / (1f + t.GetComponentsInChildren<Renderer>().Length * .01f) + (n.EndsWith("wheel") ? 1f : 0f);
                if (s > score[i]) { score[i] = s; best[i] = t; radius = Mathf.Max(.2f, r.bounds.extents.y); }
            }
            foreach (var w in best) if (w == null) return null;
            return best;
        }
    }
}
