using UnityEngine;

namespace ApexDrive
{
    public enum RaceMode { Endless = 0, TwoWay = 1, TimeAttack = 2, HeatChase = 3 }
    public enum SteerMode { Buttons = 0, Wheel = 1, Tilt = 2 }

    public static class SaveSystem
    {
        public static int Cash
        {
            get => PlayerPrefs.GetInt("ad_cash", 5000);
            set { PlayerPrefs.SetInt("ad_cash", Mathf.Max(0, value)); PlayerPrefs.Save(); }
        }

        public static int GetBest(RaceMode m) => PlayerPrefs.GetInt("ad_best_" + (int)m, 0);
        public static void SetBest(RaceMode m, int val)
        {
            if (val > GetBest(m)) { PlayerPrefs.SetInt("ad_best_" + (int)m, val); PlayerPrefs.Save(); }
        }

        public static int SelectedCar
        {
            get => PlayerPrefs.GetInt("ad_car", 0);
            set { PlayerPrefs.SetInt("ad_car", value); PlayerPrefs.Save(); }
        }

        public static int SelectedSky
        {
            get => PlayerPrefs.GetInt("ad_sky", 0);
            set { PlayerPrefs.SetInt("ad_sky", value); PlayerPrefs.Save(); }
        }

        public static RaceMode SelectedMode
        {
            get => (RaceMode)PlayerPrefs.GetInt("ad_mode", 0);
            set { PlayerPrefs.SetInt("ad_mode", (int)value); PlayerPrefs.Save(); }
        }

        public static SteerMode SelectedSteer
        {
            get => (SteerMode)PlayerPrefs.GetInt("ad_steer", 0);
            set { PlayerPrefs.SetInt("ad_steer", (int)value); PlayerPrefs.Save(); }
        }

        public static int SelectedPaint
        {
            get => PlayerPrefs.GetInt("ad_paint", 0);
            set { PlayerPrefs.SetInt("ad_paint", value); PlayerPrefs.Save(); }
        }

        public static bool IsCarUnlocked(int idx)
        {
            if (idx == 0 || idx == 4) return true;
            return PlayerPrefs.GetInt("ad_unlock_" + idx, 0) == 1;
        }

        public static void UnlockCar(int idx)
        {
            PlayerPrefs.SetInt("ad_unlock_" + idx, 1);
            PlayerPrefs.Save();
        }

        public static int GetUpgrade(string key) => PlayerPrefs.GetInt("ad_upg_" + key, 1);
        public static void SetUpgrade(string key, int lvl)
        {
            PlayerPrefs.SetInt("ad_upg_" + key, Mathf.Clamp(lvl, 1, 5));
            PlayerPrefs.Save();
        }
        public static int UpgradeCost(int lvl) => 750 * lvl;
    }
}
