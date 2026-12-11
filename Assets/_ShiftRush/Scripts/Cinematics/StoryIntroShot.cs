using Cinemachine;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ShiftRush.Cinematics
{
    /// <summary>
    /// One shot of the story intro. Its Cinemachine camera glides from the "From" mark to the "To" mark
    /// over the length of its clip on the intro Timeline, so moving or trimming the clip retimes the move.
    /// Move the From / To marks in the Scene view to change the camera path. Works while scrubbing.
    /// </summary>
    [ExecuteAlways, DefaultExecutionOrder(-50)]
    public sealed class StoryIntroShot : MonoBehaviour
    {
        [Header("Camera move")]
        public PlayableDirector director;
        public CinemachineVirtualCamera cam;
        public Transform from;
        public Transform to;
        [Tooltip("How the camera travels from the From mark to the To mark across the clip.")]
        public AnimationCurve move = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Tooltip("Lens field of view at the start and end of the shot. Lower is more zoomed in.")]
        public Vector2 fieldOfView = new(36f, 36f);
        [Tooltip("Camera roll in degrees at the start and end of the shot.")]
        public Vector2 dutch;

        [Header("While this shot is live")]
        public StoryIntroDemo.Frame framing;
        [Range(0f, .32f)] public float frameThickness;
        public bool showHelicopter;
        [Tooltip("Renderers that can cross the black borders, such as the tyre in a close-up.")]
        public Renderer[] foreground;

        Vector3 lastPos;
        Quaternion lastRot;

        void LateUpdate() => Pose();
        void Update() => Pose();

        /// <summary>0 at the start of this shot's clip, 1 at its end.</summary>
        public float Progress()
        {
            if (director == null || cam == null || director.playableAsset is not TimelineAsset timeline) return 0f;
            foreach (var track in timeline.GetOutputTracks())
            {
                if (track is not CinemachineTrack) continue;
                foreach (var clip in track.GetClips())
                {
                    if (clip.asset is not CinemachineShot shot) continue;
                    if (shot.VirtualCamera.Resolve(director) as Object != cam) continue;
                    return Mathf.Clamp01((float)((director.time - clip.start) / System.Math.Max(.01, clip.duration)));
                }
            }
            return 0f;
        }

        public void Pose()
        {
            if (cam == null || from == null || to == null) return;
            float raw = Progress();
            float t = move != null && move.length > 0 ? move.Evaluate(raw) : raw;
            Vector3 pos = Vector3.LerpUnclamped(from.position, to.position, t);
            Quaternion rot = Quaternion.SlerpUnclamped(from.rotation, to.rotation, t);
            if (pos != lastPos || rot != lastRot)
            {
                cam.transform.SetPositionAndRotation(pos, rot);
                lastPos = pos;
                lastRot = rot;
            }
            var lens = cam.m_Lens;
            float fov = Mathf.Lerp(fieldOfView.x, fieldOfView.y, t);
            float roll = Mathf.Lerp(dutch.x, dutch.y, t);
            if (!Mathf.Approximately(lens.FieldOfView, fov) || !Mathf.Approximately(lens.Dutch, roll))
            {
                lens.FieldOfView = fov;
                lens.Dutch = roll;
                cam.m_Lens = lens;
            }
        }

        void OnDrawGizmosSelected()
        {
            if (from == null || to == null) return;
            Gizmos.color = new Color(1f, .55f, .1f);
            Vector3 prev = from.position;
            for (int i = 1; i <= 16; i++)
            {
                float t = move != null && move.length > 0 ? move.Evaluate(i / 16f) : i / 16f;
                Vector3 p = Vector3.LerpUnclamped(from.position, to.position, t);
                Gizmos.DrawLine(prev, p);
                prev = p;
            }
            Gizmos.DrawWireSphere(from.position, .15f);
            Gizmos.DrawWireCube(to.position, Vector3.one * .25f);
        }
    }
}
