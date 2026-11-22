using System.Collections.Generic;
using Gloub.AI;
using UnityEngine;
using UnityEngine.AI;

namespace Gloub.Village
{
    /// <summary>
    /// A house (or an empty building plot). Families own houses, occupants sleep inside,
    /// builders raise new houses on free plots as the village grows.
    /// </summary>
    public sealed class HomeBed : VillageSpot
    {
        public int OwnerId = -1;
        public int Index;
        public int Capacity = 5;
        public bool Built = true;
        [Range(0, 1)] public float Progress = 1f;
        public Transform Visual;
        public GameObject PlotMarker;
        public TextMesh Sign;
        public TextMesh SleepText;
        public Renderer Window;
        public string FamilyName = "";

        public readonly List<GloubVillager> Occupants = new List<GloubVillager>(6);
        public bool UnderConstruction => !Built && Progress > 0f;
        public int Free => Capacity - Occupants.Count;

        NavMeshObstacle _obstacle;
        Vector3 _visualScale = Vector3.one;
        float _nextUi;

        void Awake()
        {
            _obstacle = GetComponent<NavMeshObstacle>();
            if (Visual != null) _visualScale = Visual.localScale;
            ApplyVisual();
        }

        public void SetProgress(float p)
        {
            Progress = Mathf.Clamp01(p);
            if (Progress >= 1f) Built = true;
            ApplyVisual();
        }

        public void ApplyVisual()
        {
            if (Visual != null)
            {
                bool show = Built || Progress > 0.001f;
                Visual.gameObject.SetActive(show);
                float k = Built ? 1f : Mathf.Lerp(0.12f, 0.92f, Progress);
                Visual.localScale = new Vector3(_visualScale.x, _visualScale.y * k, _visualScale.z);
            }
            if (PlotMarker != null) PlotMarker.SetActive(!Built);
            if (_obstacle == null) _obstacle = GetComponent<NavMeshObstacle>();
            if (_obstacle != null) _obstacle.enabled = Built || Progress > 0.05f;
        }

        public void SetNight(bool night)
        {
            if (Window == null) return;
            bool lit = night && Built && Occupants.Count > 0;
            if (Window.gameObject.activeSelf != lit) Window.gameObject.SetActive(lit);
        }

        void LateUpdate()
        {
            if (Time.unscaledTime < _nextUi) return;
            _nextUi = Time.unscaledTime + 0.4f;
            if (Sign != null)
            {
                string t = Built ? (Occupants.Count > 0 ? FamilyName : "À louer") : (Progress > 0f ? $"Chantier {Progress * 100f:F0}%" : "");
                if (Sign.text != t) Sign.text = t;
            }
            if (SleepText != null)
            {
                int sleeping = 0;
                for (int i = 0; i < Occupants.Count; i++)
                    if (Occupants[i] != null && Occupants[i].Inside && Occupants[i].Sleeping) sleeping++;
                string z = sleeping > 0 ? (Mathf.FloorToInt(Time.time * 1.5f) % 2 == 0 ? "z Z" : "Z z") : "";
                if (SleepText.text != z) SleepText.text = z;
                var cam = Camera.main;
                if (cam != null) SleepText.transform.rotation = Quaternion.LookRotation(SleepText.transform.position - cam.transform.position);
            }
        }
    }
}
