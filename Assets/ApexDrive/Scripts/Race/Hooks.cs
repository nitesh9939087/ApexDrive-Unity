using UnityEngine;

namespace ApexDrive
{
    // Where the parts of the life in the open world join in. Each part is written in files of its own and only says here when it wants to be asked;
    // who writes one of them need not touch Open.cs and Foot.cs. A part that is not there yet costs nothing: these methods are empty then.
    public sealed partial class Game
    {
        // Arrive: the open world is on the screen and life, town and me are there. Step: every picture while one is in it, after Life.Step. Physics: every step of the physics.
        // Leave: out of the open world. Hands: may change what the driver does. Travel: may forbid to be carried to another place, and says why.
        partial void PoliceArrive(); partial void PoliceStep(float dt); partial void PolicePhysics(float dt); partial void PoliceLeave(); partial void PoliceHands(ref Controls c); partial void PoliceTravel(ref string no);
        partial void HarmArrive(); partial void HarmStep(float dt); partial void HarmPhysics(float dt); partial void HarmLeave(); partial void HarmHands(ref Controls c);
        partial void WorkArrive(); partial void WorkStep(float dt); partial void WorkPhysics(float dt); partial void WorkLeave(); partial void WorkTravel(ref string no);
        partial void WorldArrive(); partial void WorldStep(float dt); partial void WorldLeave();
        partial void StoryArrive(); partial void StoryStep(float dt); partial void StoryPhysics(float dt); partial void StoryLeave(); partial void StoryTravel(ref string no);

        void PartsArrive() { WorldArrive(); HarmArrive(); WorkArrive(); PoliceArrive(); StoryArrive(); }
        void PartsStep(float dt) { WorldStep(dt); HarmStep(dt); WorkStep(dt); PoliceStep(dt); StoryStep(dt); }
        void PartsPhysics(float dt) { HarmPhysics(dt); WorkPhysics(dt); PolicePhysics(dt); StoryPhysics(dt); }
        void PartsLeave() { StoryLeave(); PoliceLeave(); WorkLeave(); HarmLeave(); WorldLeave(); }
        Controls PartsHands(Controls c) { HarmHands(ref c); PoliceHands(ref c); return c; }
        /// <summary>Why nobody can be carried to another place just now; null: he can.</summary>
        public string NoTravel { get { string no = null; PoliceTravel(ref no); if (no == null) WorkTravel(ref no); if (no == null) StoryTravel(ref no); return no; } }
    }

    public sealed partial class RoamHud
    {
        // Hud: builds its things once, on the area of the buttons or on the canvas. HudStep: every picture. HudFresh: for a new visit. Maps: points on the small map and on the large one, every picture.
        partial void PoliceHud(Transform canvas); partial void PoliceHudStep(float real); partial void PoliceHudFresh(); partial void PoliceMaps(Vector3 here, float scale);
        partial void WorkHud(Transform canvas); partial void WorkHudStep(float real); partial void WorkHudFresh(); partial void WorkMaps(Vector3 here, float scale);
        partial void HarmHud(Transform canvas); partial void HarmHudStep(float real); partial void HarmHudFresh();
        partial void StoryHud(Transform canvas); partial void StoryHudStep(float real); partial void StoryHudFresh(); partial void StoryMaps(Vector3 here, float scale);
        partial void TalkHud(Transform canvas); partial void TalkHudStep(float real); partial void TalkHudFresh();

        void PartsHud(Transform canvas) { WorkHud(canvas); HarmHud(canvas); PoliceHud(canvas); StoryHud(canvas); TalkHud(canvas); }
        void PartsHudStep(float real) { WorkHudStep(real); HarmHudStep(real); PoliceHudStep(real); StoryHudStep(real); TalkHudStep(real); }
        void PartsHudFresh() { WorkHudFresh(); HarmHudFresh(); PoliceHudFresh(); StoryHudFresh(); TalkHudFresh(); }
        void PartsMaps(Vector3 here, float scale) { WorkMaps(here, scale); PoliceMaps(here, scale); StoryMaps(here, scale); }
    }
}
