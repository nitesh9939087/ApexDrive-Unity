using System;
using System.Collections;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using ApexDrive.Net;
using UnityEngine;

namespace ApexDrive.Build
{
    /// <summary>
    /// The test drive of the races against other people. A server runs beside Unity ("apex-server stage 7801 7802 7"). Unity
    /// is slower than life here, so it tells the server its own time for each picture.
    /// </summary>
    public static partial class CI
    {
        static UdpClient beat;
        static void Beat() { if (beat == null) return; try { beat.Send(BitConverter.GetBytes(Time.timeAsDouble * 1000), 8, "127.0.0.1", 7802); } catch (SocketException) { } }

        static IEnumerator Until(Func<bool> yes, float seconds, string what) { float end = Time.time + seconds, real = Time.realtimeSinceStartup + 240; while (!yes() && Time.time < end && Time.realtimeSinceStartup < real) yield return null; if (!yes()) { failed = true; Note("Waited in vain for " + what + ": " + How()); } }
        static string How()
        {
            var o = Game.I.online; var n = o.net; var t = new StringBuilder(); t.Append("line ").Append(n.link).Append(' ').Append(n.trouble).Append(' ').Append(n.refused).Append(" ping ").Append(n.ping).Append(" clock ").Append(n.ClockGood).Append(" crowd ").Append(n.crowd); if (n.room != null) { t.Append(" | room ").Append(n.room.code).Append(' ').Append(n.room.phase).Append(':'); foreach (var m in n.room.members) t.Append(' ').Append(m.who.name).Append(m.ready ? "+" : ""); }
            if (n.race != null) { t.Append(" | race ").Append((n.RaceNow / 1000).ToString("0.0")).Append(" own ").Append((o.Now / 1000).ToString("0.0")).Append(" age"); foreach (var c in o.others.Values) t.Append(' ').Append((c.Age((float)o.Now) * 1000).ToString("0")); } return t.Append(" | stage ").Append(Game.I.stage).ToString();
        }

        /// <summary>online on | quick | create LAPS SKY TRACK | drive | start | ready | say N | racing | room | away SECONDS | login | loggedin | see NAME ROUND | how | leave</summary>
        static IEnumerator OnlineStep(Game g, string[] w)
        {
            var o = g.online; var n = o.net; int N(int i, int other) => i < w.Length ? int.Parse(w[i]) : other;
            switch (w[1])
            {
                case "on": beat = new UdpClient(); Beat(); NetClient.Source = () => Time.timeAsDouble * 1000; o.Name = "Nitesh"; o.wanted = true; n.Close(); Online.Other = "127.0.0.1:7801"; o.Connect(); g.menus.Open("Online"); { var p = Until(() => n.link == Link.On && n.ClockGood, 60, "the server"); while (p.MoveNext()) yield return null; } break;
                case "quick": n.Quick(); { var p = Until(() => n.room != null, 20, "a room"); while (p.MoveNext()) yield return null; } break;
                case "create": n.Create(new Rules { laps = (byte)N(2, 2), sky = (byte)N(3, 0), track = (byte)N(4, 0) }); { var p = Until(() => n.room != null, 20, "a room"); while (p.MoveNext()) yield return null; } break;
                case "start": n.Start(); break;
                case "drive": g.Begin(Mode.TimeAttack); break;     // while one waits for a quick race
                case "ready": n.Ready(true); break;
                case "say": n.Say((byte)N(2, 0)); break;
                case "racing": { var p = Until(() => g.stage == Stage.Racing && o.racing, 60, "the race"); while (p.MoveNext()) yield return null; } break;
                case "room": { var p = Until(() => n.room != null && n.room.phase == Phase.Waiting, 120, "the room after the race"); while (p.MoveNext()) yield return null; } break;
                // The phone does something else for some seconds: nothing is sent, nothing is heard.
                case "away": { o.enabled = false; o.SendMessage("OnApplicationPause", true); var was = g.me.Sim.s; { var p = Wait(N(2, 5)); while (p.MoveNext()) yield return null; } var back = typeof(Online).GetField("left", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); back.SetValue(o, DateTime.UtcNow.AddSeconds(-N(2, 5))); o.enabled = true; o.SendMessage("OnApplicationPause", false); Note("Away at " + was.ToString("0") + ", back at " + g.me.Sim.s.ToString("0")); break; }
                case "board": g.menus.ShowBoard(N(2, Wire.ByPoints)); break;
                case "pause": g.Pause(N(2, 1) == 1); break;
                case "fine": g.menus.Open("Sensitivity"); break;
                // The way of a login: the page, the code (nothing is opened here), and the yes that the make-believe bot says after a while.
                case "login": g.menus.Open("Login"); o.LogIn(); { var p = Until(() => o.Asking, 20, "a code"); while (p.MoveNext()) yield return null; } Note("Login: " + (o.asked.Link == "https://t.me/ApexTestBot?start=" + o.asked.code ? "link right" : "LINK WRONG") + ", number " + o.asked.number); break;
                case "loggedin": { var p = Until(() => o.LoggedInAs(out _), 200, "the login"); while (p.MoveNext()) yield return null; } Note("Logged in as " + n.login.who + ", name " + o.Name); break;
                // see NAME ROUND: the car of somebody on the grid, from near
                case "see": { var c = g.order.FirstOrDefault(x => x.driver == w[2]); if (!c) { Note("Nobody is called " + w[2]); break; } var eye = GameObject.Find("Eye").GetComponent<Camera>(); eye.transform.position = c.transform.TransformPoint(Quaternion.Euler(16, N(3, 215), 0) * Vector3.back * 6.4f) + Vector3.up * .3f; eye.transform.LookAt(c.transform.position + Vector3.up * .4f); eye.fieldOfView = 42; eye.nearClipPlane = .1f; g.view.All(eye.transform.position); yield return null; yield return null; Shoot(eye, "see-" + w[2] + "-" + N(3, 215), false); break; }
                // cloud earn: something is reached and has to get to the server. cloud wipe: as after the game was installed again; then login, and cloud back: is it there again?
                case "cloud":
                    if (w[2] == "earn") { g.save.credits = 5430; g.save.bought[5] = true; g.save.Level(5, 0) = 3; g.save.wins = 4; g.save.races = 9; g.save.Best(1, 5, 0) = 71.5f; g.save.car = 5; g.save.music = .35f; g.save.Keep(); Goals.Stars = 23; g.Renew(); { var p = Until(() => o.cloud.Saved, 40, "the save on the server"); while (p.MoveNext()) yield return null; } }
                    else if (w[2] == "wipe") { o.LogOut(); { var p = Until(() => !o.Known, 20, "logged out"); while (p.MoveNext()) yield return null; } var token = PlayerPrefs.GetString("apex-online-token", ""); PlayerPrefs.DeleteAll(); var none = new Save(); g.save.Take(none); g.save.Habits(none); g.Restored(); PlayerPrefs.DeleteKey("apex-season"); n.Close(); yield return null; o.Connect(); { var p = Until(() => n.link == Link.On, 40, "the server"); while (p.MoveNext()) yield return null; } Note($"CLOUD empty: {g.save.credits} coins, car {g.save.car}, stars {Goals.Stars}, fresh {g.save.Untouched_}, another phone {token != PlayerPrefs.GetString("apex-online-token", "")}"); }
                    else { { var p = Until(() => o.cloud.Saved, 40, "the save from the server"); while (p.MoveNext()) yield return null; } var s = g.save; bool all = s.credits == 5430 && s.bought[5] && s.Level(5, 0) == 3 && s.wins == 4 && s.races == 9 && s.Best(1, 5, 0) == 71.5f && s.car == 5 && Goals.Stars == 23 && Mathf.Abs(s.music - .35f) < .01f; if (!all) failed = true; Note($"CLOUD {(all ? "ALL BACK" : "SOMETHING IS MISSING")}: {s.credits} coins, car {s.car} on the stage {g.Car}, engine {s.Level(5, 0)}, wins {s.wins}, races {s.races}, lap {s.Best(1, 5, 0)}, stars {Goals.Stars}, name {o.Name}, photo {o.Photo}, word: {o.cloud.Word}"); }
                    break;
                case "leave": o.Leave(); g.ToMenu(); break;
                case "how": break;
                default: Note("Online what? " + w[1]); break;
            }
            for (int i = 0; i < 3; i++) yield return null; Note("Online " + w[1] + ": " + How());
        }
    }
}
