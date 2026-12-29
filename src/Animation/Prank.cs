using System;
using System.Collections.Generic;
using System.Linq;
using DesktopStreich.Scene;

namespace DesktopStreich.Animation
{
    /// Drehbuch des Streichs. Alle Zeiten in Sekunden nach dem Start.
    static class Prank
    {
        const double FirstCaterpillar = 4;  // bis dahin sieht alles normal aus
        const double AllAwake = 34;         // so lange dauert es, bis auch die letzte Raupe loskriecht
        const double FirstMelt = 16;        // Taskleiste beginnt zu schmelzen
        const double NextMelt = 5;          // Abstand zur Taskleiste des nächsten Monitors

        public static void Schedule(DesktopScene scene, Animator animator, Random random)
        {
            // Zufällige Reihenfolge; zuerst einzelne, danach immer mehr gleichzeitig.
            List<SceneIcon> icons = scene.Icons.Where(i => i.Label != null).OrderBy(i => random.Next()).ToList();
            for (int n = 0; n < icons.Count; n++)
            {
                double share = icons.Count == 1 ? 0 : Math.Pow((double)n / (icons.Count - 1), 0.7);
                animator.Play(new CaterpillarAnimation(icons[n], random), FirstCaterpillar + share * (AllAwake - FirstCaterpillar));
            }
            for (int n = 0; n < scene.Taskbars.Count; n++)
                animator.Play(new MeltAnimation(scene.Taskbars[n], random), FirstMelt + n * NextMelt);
        }
    }
}
