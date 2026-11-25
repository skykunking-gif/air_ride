using System.Collections;
using UnityEngine;

namespace CanyonRun
{
    public enum GateState { Waiting, Next, Passed, Missed }

    public class GateRing : MonoBehaviour
    {
        public float Radius { get; private set; }
        public bool IsTarget { get; private set; }
        public GateState State { get; private set; }

        MeshRenderer ring;
        MaterialPropertyBlock mpb;
        Coroutine anim;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseId = Shader.PropertyToID("_BaseColor");

        public void Init(float radius, bool isTarget, MeshRenderer r)
        {
            Radius = radius; IsTarget = isTarget; ring = r;
            mpb = new MaterialPropertyBlock();
            SetState(GateState.Waiting);
        }

        Color BaseColor => IsTarget ? Palette.Warn : Palette.Accent;

        public void SetState(GateState s)
        {
            State = s;
            if (anim != null) { StopCoroutine(anim); anim = null; }
            ring.transform.localScale = Vector3.one * Radius;
            ring.gameObject.SetActive(s == GateState.Waiting || s == GateState.Next);
            Apply(s == GateState.Next ? 1f : 0f);
        }

        void Apply(float highlight)
        {
            var c = BaseColor;
            float intensity = Mathf.Lerp(1.2f, 6f, highlight);
            mpb.SetColor(BaseId, Color.Lerp(c * 0.7f, c, highlight));
            mpb.SetColor(EmissionId, c * intensity);
            ring.SetPropertyBlock(mpb);
        }

        void Update()
        {
            if (State == GateState.Next && anim == null)
                Apply(0.75f + 0.25f * Mathf.Sin(Time.time * 6f));
        }

        // 通過：拡大して消える
        public void Pass()
        {
            State = GateState.Passed;
            if (anim != null) StopCoroutine(anim);
            anim = StartCoroutine(PopOut(1.35f, Palette.Accent));
        }

        public void Miss()
        {
            State = GateState.Missed;
            if (anim != null) StopCoroutine(anim);
            anim = StartCoroutine(PopOut(0.6f, Palette.Warn));
        }

        IEnumerator PopOut(float endScale, Color flash)
        {
            mpb.SetColor(EmissionId, flash * 5f);
            ring.SetPropertyBlock(mpb);
            yield return Ease.Tween(0.35f, t =>
            {
                ring.transform.localScale = Vector3.one * Radius * Mathf.Lerp(1f, endScale, t);
                mpb.SetColor(EmissionId, flash * Mathf.Lerp(5f, 0f, t));
                ring.SetPropertyBlock(mpb);
            }, Ease.OutCubic, unscaled: false);
            ring.gameObject.SetActive(false);
            anim = null;
        }
    }
}
