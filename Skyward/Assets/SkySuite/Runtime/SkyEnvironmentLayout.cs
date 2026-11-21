using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkySuite
{
    /// <summary>Editor-authored decoration; gameplay targets remain owned by the game.</summary>
    [DisallowMultipleComponent]
    public sealed class SkyEnvironmentLayout : MonoBehaviour
    {
        [Tooltip("Cloudreach, Rainkeeper or Skyward. Prevents a layout being adopted by the wrong game.")]
        public string Game;
        [Tooltip("Decoration around the player. Local coordinates use the game's home anchor.")]
        public Transform Home;
        [Tooltip("Background decoration. In Skyward this moves with the scenery during ascent.")]
        public Transform Scenery;
        public bool HasHome => Home;
        public bool HasScenery => Scenery;

        public Transform AdoptHome(Transform parent) => Adopt(Home, parent);
        public Transform AdoptScenery(Transform parent) => Adopt(Scenery, parent);

        static Transform Adopt(Transform part, Transform parent)
        {
            if (!part || !parent) return null;
            // Preserve the authored local composition and unit scale. The layout
            // root is an editor preview origin; runtime calibration supplies it.
            if (part.parent != parent) part.SetParent(parent, false);
            return part;
        }

        public static SkyEnvironmentLayout Resolve(SkyGameBase game, SkyEnvironmentLayout assigned)
        {
            if (assigned)
            {
                if (!string.IsNullOrEmpty(assigned.Game) && !string.Equals(assigned.Game, game.GameTitle, StringComparison.Ordinal))
                    throw new InvalidOperationException("The environment layout is for " + assigned.Game + ", not " + game.GameTitle + ".");
                if (!assigned.gameObject.scene.IsValid())
                {
                    assigned = Instantiate(assigned);
                    SceneManager.MoveGameObjectToScene(assigned.gameObject, game.gameObject.scene);
                }
                return assigned;
            }
            SkyEnvironmentLayout found = null;
            foreach (var candidate in FindObjectsByType<SkyEnvironmentLayout>(FindObjectsSortMode.None))
            {
                if (!candidate.isActiveAndEnabled || candidate.gameObject.scene != game.gameObject.scene || candidate.Game != game.GameTitle) continue;
                if (found)
                    throw new InvalidOperationException("More than one " + game.GameTitle + " environment layout is active. Assign the intended layout on the game component.");
                found = candidate;
            }
            return found;
        }

        void Reset()
        {
            Home = transform.Find("Home"); Scenery = transform.Find("Scenery");
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.25f, 0.75f, 0.65f, 0.85f);
            Gizmos.DrawWireSphere(transform.position, 0.12f);
            Gizmos.DrawRay(transform.position, transform.forward);
        }
    }
}
