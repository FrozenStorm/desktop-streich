using System;
using System.Collections.Generic;
using System.Linq;
using DesktopStreich.Scene;

namespace DesktopStreich.Animation
{
    /// Drehbuch des Streichs. Beginnt mit dem ersten Klick auf ein Icon, alle Zeiten in Sekunden danach.
    static class Prank
    {
        const double ClickedCaterpillar = 0.4; // das angeklickte Icon verwandelt sich sofort
        const double NextCaterpillar = 4;
        const double AllAwake = 30;            // so lange dauert es, bis auch die letzte Raupe loskriecht
        const double FirstMelt = 12;           // Taskleiste beginnt zu schmelzen
        const double NextMelt = 5;             // Abstand zur Taskleiste des nächsten Monitors

        /// clicked darf null sein.
        public static void Schedule(DesktopScene scene, Animator animator, SceneIcon clicked, Random random)
        {
            if (clicked != null && clicked.Label != null)
                animator.Play(new CaterpillarAnimation(clicked, random), ClickedCaterpillar);

            // Die anderen in zufälliger Reihenfolge; zuerst einzelne, danach immer mehr gleichzeitig.
            List<SceneIcon> icons = scene.Icons.Where(i => i.Label != null && i != clicked).OrderBy(i => random.Next()).ToList();
            for (int n = 0; n < icons.Count; n++)
            {
                double share = icons.Count == 1 ? 0 : Math.Pow((double)n / (icons.Count - 1), 0.7);
                animator.Play(new CaterpillarAnimation(icons[n], random), NextCaterpillar + share * (AllAwake - NextCaterpillar));
            }
            for (int n = 0; n < scene.Taskbars.Count; n++)
                animator.Play(new MeltAnimation(scene.Taskbars[n], random), FirstMelt + n * NextMelt);
        }
    }
}
