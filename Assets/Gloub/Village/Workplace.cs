using UnityEngine;

namespace Gloub.Village
{
    public enum PlaceType { Place, Taverne, Grenier, Marche, Mairie, Ecole, Infirmerie, Atelier, PosteDeGarde, Champ, Etang, Cimetiere, Buisson }

    /// <summary>A public building or area. Gloubs work, eat, learn, heal, mourn or have fun here.</summary>
    public sealed class Workplace : VillageSpot
    {
        public PlaceType Type;
        public string Label;
        public float Radius = 1.6f;

        public Vector3 RandomPoint(System.Random r)
        {
            var c = ApproachPoint;
            float a = (float)r.NextDouble() * Mathf.PI * 2f;
            float d = (float)r.NextDouble() * Radius;
            var p = new Vector3(c.x + Mathf.Cos(a) * d, c.y, c.z + Mathf.Sin(a) * d);
            if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) return hit.position;
            return c;
        }
    }
}
