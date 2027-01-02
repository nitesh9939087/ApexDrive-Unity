using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Threading.Tasks;
using LiteNetLib;
using LiteNetLib.Utils;

namespace ApexDrive.Net
{
    public enum Link { Off, Connecting, On, Lost }

    /// <summary>
    /// The phone's side of the line to the server: connects, connects again after a hole in the network, keeps the clock
    /// of the server, and holds what the server last said. Poll() has to be called for each picture; all events come from there.
    /// </summary>
    public sealed class NetClient
    {
        /// <summary>One clock for tests that run faster than life.</summary>
        public static double Pace = 1;
        static readonly Stopwatch watch = Stopwatch.StartNew(); static double Now => Source != null ? Source() : watch.Elapsed.TotalMilliseconds * Pace;
        /// <summary>Another clock, in ms, for tests that cannot keep up with life.</summary>
        public static Func<double> Source;

        public Link link { get; private set; } public Refusal refused { get; private set; } public string trouble { get; private set; } = "";
        public ushort id { get; private set; } public ushort rating { get; private set; } public int races { get; private set; } public int wins { get; private set; } public int crowd { get; private set; }
        /// <summary>While one waits for a quick race: so many people are driving one just now.</summary>
        public int racing { get; private set; }
        public RoomInfo room { get; private set; } public RaceInfo race { get; private set; }
        /// <summary>How the login with Telegram stands. Old servers never say anything about it.</summary>
        public LoginNews login { get; private set; }
        /// <summary>The numbers of the photos of all drivers that the server has spoken of, by the id of the driver. See Photo.</summary>
        public readonly Dictionary<ushort, uint> photos = new Dictionary<ushort, uint>(); public uint PhotoOf(ushort driver) => photos.TryGetValue(driver, out var n) ? n : 0; int boardOf = -1; uint[] boardPhotos;
        public readonly Dictionary<byte, CarNews> cars = new Dictionary<byte, CarNews>();
        public readonly List<ResultRow> result = new List<ResultRow>(); public bool resultFinal { get; private set; }

        public event Action<RoomInfo> RoomChanged; public event Action<Refusal> Refused; public event Action<RaceInfo> RaceStarts; public event Action<CarNews> CarMoved; public event Action<CarState, int> Resumed; public event Action<byte, int, int> CarFinished; public event Action ResultReady; public event Action<ushort, byte> Said; public event Action<byte, List<BoardRow>> BoardCame; public event Action<LoginNews> LoginCame; public event Action<uint, byte[]> PhotoCame; public event Action<string, int, byte[]> KeptCame;
        /// <summary>The open world: who is there (All: the list is whole, own: the number of the own car), a car that has moved, a dot on the map, a word.</summary>
        public event Action<RoamersNews, byte, List<Roamer>> RoamersCame; public event Action<byte, RoverState> RoverMoved; public event Action<byte, float, float> DotMoved; public event Action<byte, byte> CalledOut; readonly List<Roamer> roamers = new List<Roamer>(); public event Action Changed;

        // --- What only newer servers know (see Able) ---
        /// <summary>What the server understands beyond races and dots on the map, 0: an older one. And its version in words.</summary>
        public byte able { get; private set; } public string word { get; private set; } = "";
        /// <summary>The number of the map that the town of the server is made of, 0: it has none.</summary>
        public uint townMap { get; private set; } public bool HasTown => able > 0 && townMap != 0;
        /// <summary>The cars of the town that are near.</summary>
        public readonly TownMirror town = new TownMirror(); byte townWants = 20;
        /// <summary>Somebody writes something (slot 255: the server itself); what somebody is; an officer is holding somebody (0 to 1); an arrest: officer, the other one, stars, pay; a street race; a lift: step, guest, host.</summary>
        public event Action<Talk, byte, string> Talked; public event Action<byte, Role> RoleCame; public event Action<byte, byte, float> Holding; public event Action<byte, byte, int, int> Arrested; public event Action<DashNews> DashCame; public event Action<LiftStep, byte, byte> LiftCame;
        /// <summary>The gates of the street race that was drawn up last.</summary>
        public readonly List<Dash.Gate> gates = new List<Dash.Gate>();

        NetManager net; NetPeer peer; EventBasedNetListener ears; readonly NetDataWriter w = new NetDataWriter(); string host; int port; byte[] token; Profile who; uint circuit; bool wanted; double nextTry, lostAt, nextTime, offset, bestTrip = 1e9; int samples; Task<IPAddress[]> asking; bool wasOn;

        /// <summary>The time of the server in ms.</summary>
        public double ServerNow => Now + offset;
        /// <summary>ms since GO, below zero before it.</summary>
        public double RaceNow => race == null ? 0 : ServerNow - race.goAt;
        public bool ClockGood => samples >= 3;

        // --- Connection -----------------------------------------------------------------------------------------
        /// <summary>address: name or number of the server, with ":port" when it is not the usual one.</summary>
        public void Connect(string address, byte[] token, Profile who, uint circuit)
        {
            Close(); if (!Split(address, out host, out port)) { trouble = "This is not an address"; link = Link.Off; Changed?.Invoke(); return; } this.token = token; this.who = who; this.circuit = circuit; wanted = true; able = 0; word = ""; townMap = 0; town.Clear(); wasOn = false; refused = Refusal.None; trouble = ""; lostAt = Now; samples = 0; bestTrip = 1e9;
            ears = new EventBasedNetListener(); ears.PeerConnectedEvent += p => { peer = p; }; ears.PeerDisconnectedEvent += Gone; ears.NetworkReceiveEvent += (p, r, ch, m) => { try { Hear(r); } catch (Exception e) { trouble = "Strange news: " + e.GetType().Name; } finally { r.Recycle(); } };
            net = new NetManager(ears) { UpdateTime = 5, DisconnectTimeout = 7000, PingInterval = 1000, ReconnectDelay = 400, MaxConnectAttempts = 8, UnsyncedEvents = false, IPv6Enabled = true, DisconnectOnUnreachable = false, EnableStatistics = true }; if (!net.Start()) { trouble = "No network"; link = Link.Off; wanted = false; Changed?.Invoke(); return; } Ask();
        }
        public static bool Split(string address, out string host, out int port)
        {
            host = (address ?? "").Trim(); port = Wire.Port; int c = host.LastIndexOf(':'); if (c > 0 && host.IndexOf(':') == c) { if (!int.TryParse(host.Substring(c + 1), out port) || port < 1 || port > 65535) return false; host = host.Substring(0, c); }
            if (host.Length == 0 || host.Length > 200) return false; foreach (char l in host) if (!(char.IsLetterOrDigit(l) || l == '.' || l == '-' || l == ':')) return false; return true;
        }
        void Ask() { link = wasOn ? Link.Lost : Link.Connecting; asking = IPAddress.TryParse(host, out var ip) ? Task.FromResult(new[] { ip }) : Dns.GetHostAddressesAsync(host); Changed?.Invoke(); }

        void Dial(IPAddress to)
        {
            w.Reset(); w.Put(Wire.Hello); w.Put(Wire.Version); w.Put(circuit); w.Put((byte)token.Length); w.Put(token); who.Write(w); peer = net.Connect(new IPEndPoint(to, port), w) as NetPeer;
        }

        void Gone(NetPeer p, DisconnectInfo why)
        {
            if (p != peer && peer != null) return; peer = null; if (why.AdditionalData != null && why.AdditionalData.AvailableBytes > 0) refused = (Refusal)why.AdditionalData.GetByte();
            if (refused != Refusal.None) { wanted = false; link = Link.Off; room = null; race = null; Refused?.Invoke(refused); Changed?.Invoke(); return; }
            if (!wanted) { link = Link.Off; Changed?.Invoke(); return; }
            if (link == Link.On) { wasOn = true; lostAt = Now; } trouble = why.Reason == DisconnectReason.Timeout || why.Reason == DisconnectReason.ConnectionFailed ? "The server does not answer" : "The line broke";
            // In a race one tries longer: the computer keeps the car moving until the driver is back.
            if (Now - lostAt > (wasOn ? 45000 : 12000) * Pace) { wanted = false; link = Link.Off; room = null; race = null; Changed?.Invoke(); return; } link = wasOn ? Link.Lost : Link.Connecting; nextTry = Now + 1200 * Pace; Changed?.Invoke();
        }

        public void Close()
        {
            wanted = false; if (net != null) { peer?.Disconnect(); net.Stop(true); } net = null; peer = null; asking = null; link = Link.Off; room = null; race = null; login = default; able = 0; townMap = 0; town.Clear(); photos.Clear(); cars.Clear(); result.Clear(); resultFinal = false; nextTry = 0;
        }

        public void Poll()
        {
            if (net == null) return; net.PollEvents(); if (net == null) return;
            if (asking != null && asking.IsCompleted)
            {
                var a = asking; asking = null; IPAddress to = null; if (a.Status == TaskStatus.RanToCompletion) { foreach (var x in a.Result) if (x.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) { to = x; break; } if (to == null && a.Result.Length > 0) to = a.Result[0]; }
                if (to != null) Dial(to); else { var _ = a.Exception; trouble = "Nobody knows this address"; if (Now - lostAt > 12000 * Pace && !wasOn) { wanted = false; link = Link.Off; Changed?.Invoke(); } else nextTry = Now + 2000 * Pace; }
            }
            if (wanted && peer == null && asking == null && nextTry > 0 && Now > nextTry) { nextTry = 0; Ask(); }
            if (link == Link.On && Now > nextTime) { nextTime = Now + (samples < 8 ? 120 : race != null ? 1500 : 4000) * Pace; w.Reset(); w.Put((byte)FromPhone.Time); w.Put(Now); Go(DeliveryMethod.Unreliable); }
        }

        // --- What the phone says ---------------------------------------------------------------------------------
        bool Begin(FromPhone what) { if (link != Link.On || peer == null) return false; w.Reset(); w.Put((byte)what); return true; }
        // Sent at once, not with the next beat of the network thread.
        void Go(DeliveryMethod how) { peer.Send(w, how); net.TriggerUpdate(); }
        void Sure() => Go(DeliveryMethod.ReliableOrdered);
        public void SetProfile(Profile p) { who = p; if (!Begin(FromPhone.Profile)) return; p.Write(w); Sure(); }
        public void Quick() { if (Begin(FromPhone.Quick)) Sure(); }
        public void Create(Rules r) { if (!Begin(FromPhone.Create)) return; r.Write(w); Sure(); }
        public void Join(string code) { if (!Begin(FromPhone.Join)) return; w.Put(code, 8); Sure(); }
        public void Leave() { if (Begin(FromPhone.Leave)) Sure(); room = null; race = null; cars.Clear(); result.Clear(); resultFinal = false; }
        public void Ready(bool on) { if (!Begin(FromPhone.Ready)) return; w.Put(on); Sure(); }
        public void SetRules(Rules r) { if (!Begin(FromPhone.Rules)) return; r.Write(w); Sure(); }
        public void Start() { if (Begin(FromPhone.Start)) Sure(); }
        /// <summary>The game was away for a while and asks where its car is now.</summary>
        public void Back() { if (race == null || !Begin(FromPhone.Back)) return; w.Put(race.race); Sure(); }
        public void Say(byte phrase) { if (!Begin(FromPhone.Say)) return; w.Put(phrase); Sure(); }
        public void AskBoard(byte sky) { if (!Begin(FromPhone.Board)) return; w.Put(sky); Sure(); }
        public void Send(CarState s) { if (race == null || !s.Sound || !Begin(FromPhone.State)) return; w.Put(race.race); s.Write(w); Go(DeliveryMethod.Sequenced); }
        /// <summary>of, number: whose progress this phone has, and how new it was. saved: what it is now, null to ask only.</summary>
        public bool Keep(string of, int number, byte[] saved) { if (!Begin(FromPhone.Keep)) return false; w.Put(of ?? "", 16); w.Put(number); w.Put((ushort)(saved?.Length ?? 0)); if (saved != null) w.Put(saved); Sure(); return true; }
        /// <summary>Into the open world with others, or out of it. What the own car does there, and a word to all.</summary>
        public void Roam(bool on) { if (!Begin(FromPhone.Roam)) return; w.Put(on); Sure(); if (on) { room = null; race = null; cars.Clear(); } }
        public void Rove(in RoverState s) { if (!s.Sound || !Begin(FromPhone.Rove)) return; s.Write(w); Go(DeliveryMethod.Sequenced); }
        public void Call(byte phrase) { if (!Begin(FromPhone.Call)) return; w.Put(phrase); Sure(); }
        /// <summary>So many cars of the town this phone can show.</summary>
        public void WantTown(int cars) { byte n = (byte)Math.Clamp(cars, 0, 24); if (n == townWants) return; townWants = n; TellAble(); }
        void TellAble() { if (able == 0 || !Begin(FromPhone.Able)) return; w.Put(Able.Level); w.Put(townWants); Sure(); }
        public void Hit(in TownHit h) { if (able == 0 || !Begin(FromPhone.Hit)) return; h.Write(w); Sure(); }
        public void Write(Talk where, string text) { if (able == 0 || !Begin(FromPhone.Talk)) return; w.Put((byte)where); w.Put(text, Manners.Most); Sure(); }
        public void Report(byte slot) { if (able == 0 || !Begin(FromPhone.Report)) return; w.Put(slot); Sure(); }
        public void Be(Role r) { if (able == 0 || !Begin(FromPhone.Duty)) return; r.Write(w); Sure(); }
        public void AskDash(DashAsk what, byte slot) { if (able == 0 || !Begin(FromPhone.Dash)) return; w.Put((byte)what); w.Put(slot); Sure(); }
        public void AskLift(LiftAsk what, byte slot) { if (able == 0 || !Begin(FromPhone.Lift)) return; w.Put((byte)what); w.Put(slot); Sure(); }
        public void AskPhoto(uint number) { if (!Begin(FromPhone.Face)) return; w.Put(number); Sure(); }
        public void Login(LoginWish wish) { if (!Begin(FromPhone.Login)) return; w.Put((byte)wish); Sure(); }

        // --- What the server says --------------------------------------------------------------------------------
        void Hear(NetPacketReader r)
        {
            switch ((FromServer)r.GetByte())
            {
                case FromServer.Time: { double sent = r.GetDouble(), there = r.GetDouble(); Clock(sent, there); break; }
                case FromServer.Cars:
                {
                    byte which = r.GetByte(); int now = r.GetInt(), n = r.GetByte(); if (race == null || which != race.race) break;
                    for (int i = 0; i < n; i++) { var c = CarNews.Read(r, now); cars[c.car] = c; CarMoved?.Invoke(c); } break;
                }
                case FromServer.Welcome:
                {
                    able = 0; townMap = 0; town.Clear(); id = r.GetUShort(); rating = r.GetUShort(); races = r.GetInt(); wins = r.GetInt(); crowd = r.GetInt(); racing = 0; double there = r.GetDouble(); if (samples == 0) offset = there - Now; samples = 0; bestTrip = 1e9; nextTime = 0; bool still = r.GetBool(); link = Link.On; trouble = ""; if (!still) { room = null; if (race != null) { race = null; cars.Clear(); } } Changed?.Invoke(); break;
                }
                case FromServer.Room: { room = RoomInfo.Read(r); RoomChanged?.Invoke(room); break; }
                case FromServer.NoRoom: { room = null; race = null; cars.Clear(); var why = (Refusal)r.GetByte(); RoomChanged?.Invoke(null); if (why != Refusal.None) Refused?.Invoke(why); break; }
                case FromServer.Race: { var o = RaceInfo.Read(r); bool same = race != null && race.race == o.race && race.goAt == o.goAt; race = o; if (same) break; cars.Clear(); result.Clear(); resultFinal = false; RaceStarts?.Invoke(o); break; }
                case FromServer.Resume: { byte which = r.GetByte(); var s = CarState.Read(r); int laps = r.GetSByte(); if (race != null && which == race.race) Resumed?.Invoke(s, laps); break; }
                case FromServer.Finished: { byte which = r.GetByte(), car = r.GetByte(); int time = r.GetInt(), best = r.GetInt(); if (race != null && which == race.race) CarFinished?.Invoke(car, time, best); break; }
                case FromServer.Result: { byte which = r.GetByte(); resultFinal = r.GetBool(); rating = r.GetUShort(); races = r.GetInt(); wins = r.GetInt(); int n = r.GetByte(); result.Clear(); for (int i = 0; i < n; i++) result.Add(ResultRow.Read(r)); ResultReady?.Invoke(); break; }
                case FromServer.Say: { ushort from = r.GetUShort(); Said?.Invoke(from, r.GetByte()); break; }
                case FromServer.Board: { byte sky = r.GetByte(); int n = r.GetByte(); var rows = new List<BoardRow>(); for (int i = 0; i < n; i++) { var o = BoardRow.Read(r); if (boardOf == sky && i < boardPhotos.Length) o.photo = boardPhotos[i]; rows.Add(o); } BoardCame?.Invoke(sky, rows); break; }
                case FromServer.Refused: { Refused?.Invoke((Refusal)r.GetByte()); break; }
                case FromServer.Crowd: { crowd = r.GetInt(); Changed?.Invoke(); break; }
                case FromServer.Around: { racing = r.GetUShort(); Changed?.Invoke(); break; }
                case FromServer.Login: { login = LoginNews.Read(r); LoginCame?.Invoke(login); Changed?.Invoke(); break; }
                case FromServer.Faces: { int n = r.GetByte(); for (int i = 0; i < n; i++) { ushort of = r.GetUShort(); photos[of] = r.GetUInt(); } Changed?.Invoke(); break; }
                case FromServer.BoardFaces: { boardOf = r.GetByte(); boardPhotos = new uint[r.GetByte()]; for (int i = 0; i < boardPhotos.Length; i++) boardPhotos[i] = r.GetUInt(); break; }
                case FromServer.Face: { uint number = r.GetUInt(); int n = r.GetUShort(); if (n > Photo.MostBytes || n > r.AvailableBytes) break; var b = new byte[n]; r.GetBytes(b, n); if (Photo.Number(b) == number && Photo.Good(b)) PhotoCame?.Invoke(number, b); break; }
                case FromServer.Kept: { string of = r.GetString(16); int number = r.GetInt(), n = r.GetUShort(); if (n > r.AvailableBytes) break; byte[] b = null; if (n > 0) { b = new byte[n]; r.GetBytes(b, n); } KeptCame?.Invoke(of, number, b); break; }
                case FromServer.Roamers: { var what = (RoamersNews)r.GetByte(); byte own = r.GetByte(); int n = r.GetByte(); roamers.Clear(); for (int i = 0; i < n; i++) roamers.Add(Roamer.Read(r)); RoamersCame?.Invoke(what, own, roamers); break; }
                case FromServer.Rovers: { int now = r.GetInt(), n = r.GetByte(); for (int i = 0; i < n; i++) { byte slot = r.GetByte(); int age = r.GetUShort(); var s = RoverState.ReadBody(r); s.time = unchecked(now - age); RoverMoved?.Invoke(slot, s); } break; }
                case FromServer.Dots: { int n = r.GetByte(); for (int i = 0; i < n; i++) { byte slot = r.GetByte(); float x = r.GetShort() / 16f, z = r.GetShort() / 16f; DotMoved?.Invoke(slot, x, z); } break; }
                case FromServer.Called: { byte slot = r.GetByte(); CalledOut?.Invoke(slot, r.GetByte()); break; }
                case FromServer.Able: { able = r.GetByte(); word = r.GetString(16); townMap = r.GetUInt(); TellAble(); Changed?.Invoke(); break; }
                case FromServer.Town: { double now = ServerNow, at = now + Plains.Since(Plains.Stamp(now), r.GetInt()); int n = r.GetByte(); for (int i = 0; i < n; i++) if (TownCar.Read(r, out var c)) town.Take(c, at, now); else town.Gone(c.number); break; }
                case FromServer.Near: { int now = r.GetInt(), n = r.GetByte(); for (int i = 0; i < n; i++) { byte slot = r.GetByte(); int age = r.GetByte() * 4; var s = RoverState.ReadSlim(r); s.time = unchecked(now - age); RoverMoved?.Invoke(slot, s); } break; }
                case FromServer.Talked: { var where = (Talk)r.GetByte(); byte slot = r.GetByte(); var t = r.GetString(Manners.Most + 20); Talked?.Invoke(where, slot, t); break; }
                case FromServer.Duties: { int n = r.GetByte(); for (int i = 0; i < n; i++) { byte slot = r.GetByte(); RoleCame?.Invoke(slot, Role.Read(r)); } break; }
                case FromServer.Hold: { byte officer = r.GetByte(), other = r.GetByte(); Holding?.Invoke(officer, other, r.GetByte() / 255f); break; }
                case FromServer.Arrest: { byte officer = r.GetByte(), other = r.GetByte(), stars = r.GetByte(); Arrested?.Invoke(officer, other, stars, r.GetUShort()); break; }
                case FromServer.Dash: { var d = DashNews.Read(r, gates); DashCame?.Invoke(d); break; }
                case FromServer.Lift: { var step = (LiftStep)r.GetByte(); byte guest = r.GetByte(); LiftCame?.Invoke(step, guest, r.GetByte()); break; }
                case FromServer.Score: { rating = r.GetUShort(); races = r.GetInt(); wins = r.GetInt(); Changed?.Invoke(); break; }
            }
        }

        // The answer that was quickest tells the time best. The clock is turned softly, so that no car jumps.
        void Clock(double sent, double there)
        {
            double now = Now, trip = now - sent; if (trip < 0 || trip > 5000 * Pace) return; double says = there + trip * .5 - now; bestTrip = Math.Min(bestTrip * 1.02 + .1, 1e9); samples++;
            if (samples == 1 || trip <= bestTrip) { bestTrip = Math.Min(bestTrip, trip); double off = says - offset; offset += samples <= 8 || Math.Abs(off) > 150 * Pace ? off : off * .35; } else if (trip < bestTrip * 1.5) offset += (says - offset) * .06;
        }
        /// <summary>ms to the server and back, measured by the network thread itself: how long a picture takes to draw is not in it.</summary>
        public int ping => peer == null ? 0 : peer.RoundTripTime;
        /// <summary>The same for people to read: the middle of the last seconds, without the jumps that every phone network makes, and changed only when it really has.</summary>
        public int CalmPing
        {
            get
            {
                if (peer == null || link != Link.On) { trips.Clear(); calm = 0; return 0; } if (Now < nextTrip) return calm; nextTrip = Now + 500 * Pace; if (peer.RoundTripTime <= 0) return calm; trips.Add(peer.RoundTripTime); if (trips.Count > 15) trips.RemoveAt(0);
                var s = new List<int>(trips); s.Sort(); int mid = s[s.Count / 2]; if (calm == 0 || Math.Abs(mid - calm) > Math.Max(4, calm / 10)) calm = mid; return calm;
            }
        }
        readonly List<int> trips = new List<int>(); int calm; double nextTrip;
        /// <summary>The clock of a phone stands still while it sleeps: asks the server for the time again.</summary>
        public void Resync() { samples = 0; bestTrip = 1e9; nextTime = 0; }
        public NetStatistics Traffic => net?.Statistics;
    }
}
