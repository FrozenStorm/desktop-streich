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
        const double FirstMelt = 12;           // Taskleiste beginnt spätestens dann zu schmelzen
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
            List<MeltAnimation> melts = scene.Taskbars.Select(t => new MeltAnimation(t, random)).ToList();
            for (int n = 0; n < melts.Count; n++)
            {
                animator.Play(melts[n], FirstMelt + n * NextMelt);
                MeltAnimation clickedMelt = melts[n];
                // Wer die Leiste anklickt, bringt sie sofort zum Schmelzen, die anderen folgen.
                scene.Taskbars[n].Clicked = delegate(double x)
                {
                    clickedMelt.StartAt(x);
                    animator.Hurry(clickedMelt, 0);
                    int next = 1;
                    foreach (var other in melts) if (other != clickedMelt) animator.Hurry(other, NextMelt * next++);
                };
            }
        }
    }
}
