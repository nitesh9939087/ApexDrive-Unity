using UnityEngine;

namespace ApexDrive
{
    // How whole the own car is: a small bar beside the one for the fuel, left of the speed.
    public sealed partial class RoamHud
    {
        RectTransform harmBox; Shape harmBar; int harmShown = -1;

        partial void HarmHud(Transform canvas)
        {
            harmBox = Ui.Box(area, "Condition", B, M, -230, 43, 14, 62); Ui.Alone(harmBox); Ui.Panel(harmBox, Ui.Glass, 6); harmBar = Ui.Panel(Ui.Box(harmBox, "Full", B, B, 0, 4, 7, 54), Ui.Green, 3);
            // A little car above it, as the F stands above the fuel.
            Line(Ui.Box(harmBox, "Sign", T, M, 0, 9, 10, 10), "Car", 1.6f, Ui.Muted, new Vector2(-7, -3), new Vector2(-7, 0), new Vector2(-3.5f, .8f), new Vector2(-1.5f, 3.6f), new Vector2(3, 3.6f), new Vector2(4.6f, .8f), new Vector2(7, 0), new Vector2(7, -3), new Vector2(-7, -3)); harmBox.gameObject.SetActive(false);
        }
        partial void HarmHudFresh() => harmShown = -1;

        partial void HarmHudStep(float real)
        {
            if (!harmBox) return; bool on = fuelBox && fuelBox.gameObject.activeSelf && ApexDrive.Harm.Now != null; if (harmBox.gameObject.activeSelf != on) harmBox.gameObject.SetActive(on); if (!on) return;
            // In steps of a pixel, so that the bar is only built anew when it changes; a car that smokes blinks.
            float h = ApexDrive.Harm.Health; int high = Mathf.RoundToInt(Mathf.Max(3, 54 * h)); bool dark = h < ApexDrive.Harm.Smokes && Mathf.Repeat(Time.unscaledTime, 1) > .6f; int now = high * 2 + (dark ? 1 : 0); if (now == harmShown) return; harmShown = now;
            harmBar.rectTransform.sizeDelta = new Vector2(7, high); var tone = h < ApexDrive.Harm.Smokes ? Ui.Red : h < ApexDrive.Harm.Felt ? Ui.Accent : Ui.Green; if (dark) tone.a = .35f; harmBar.Tone(tone);
        }
    }
}
