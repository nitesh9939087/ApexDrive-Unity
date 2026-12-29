# The race server

Runs the online races: rooms, QUICK RACE, laps, places and points. Only people race, there are no computer cars. It is one small
program for Linux. A free machine of Oracle (Ampere A1, 2 cores, 12 GB) carries far more people than it will meet at first:
a race of ten takes 1 to 2 % of one core of that kind, and a person in it about 13 KB a second.

## Put it on an Oracle machine

**1. The machine.** In the [Oracle console](https://cloud.oracle.com/compute/instances): *Create instance*, image
**Ubuntu 24.04** (Oracle Linux works too), shape **VM.Standard.A1.Flex**, with a public IPv4 address. Keep the SSH key it offers.
Under *Advanced options > Management > cloud-init script* you can paste this at once; then step 2 is done as well:

```
#!/bin/bash
curl -fsSL https://github.com/nitesh9939087/ApexDrive-Unity/releases/download/server/install.sh | bash
```

**2. The server.** On a machine that you already have, sign in with SSH and run

```
curl -fsSL https://github.com/nitesh9939087/ApexDrive-Unity/releases/download/server/install.sh | sudo bash
```

It fetches the program, starts it, lets it start with the machine, and opens UDP port 7777 in the machine's own firewall.
The same command again brings a newer version. Drivers, points and best laps stay in `/var/lib/apex-server`.

**3. The door of the cloud.** Oracle has a second firewall, and only you can open it:
[Virtual cloud networks](https://cloud.oracle.com/networking/vcns) > your network > *Security lists* (or the *Security* tab) >
*Default Security List* > **Add ingress rules**: source `0.0.0.0/0`, IP protocol **UDP**, destination port **7777**.
Not TCP: with TCP nothing arrives.

**4. The address.** Write the public IP of the machine as one line into `Assets/ApexDrive/Resources/server.txt` and build the game.
Players never see or type it: they press QUICK RACE or MAKE A ROOM, or type the code of a room.

### Does it answer?

```
/opt/apex-server/apex-server ping 127.0.0.1        # on the machine
apex-server ping THE.PUBLIC.IP                     # from another computer
sudo journalctl -u apex-server -f                  # what it is doing
```

The first answers and the second does not: step 3 is missing. To try a race with only one phone,
`apex-server robots 3 THE.PUBLIC.IP` lets three make-believe phones drive in QUICK RACE until Ctrl+C.

### Login with Telegram

Players can log in with Telegram: name, photo, points, best laps and everything they have reached in the game (coins, cars, upgrades,
stars, records) are then kept on the server and come back on any phone, also after the game was deleted. For that the server needs a bot.
Get its token from [@BotFather](https://t.me/BotFather) and run this on the machine:

```
sudo /opt/apex-server/apex-server telegram
```

It asks for the token, tries it, and starts the server again. The token stays in `/var/lib/apex-server/telegram.txt`, which only the
server can read. Never put it into the game, the repository or a chat: who has it, has the bot. If it got out, BotFather makes a new one.

* A bot can only work for one program. If a program of yours already uses it, stop that one or take another bot.
* No door has to be opened: the server asks Telegram by itself (HTTPS, outgoing).
* What happens: the game shows a number and opens `t.me/BOT?start=CODE`. The code is good once and for five minutes. The bot asks
  "Log in to Apex Drive?" with that number, and only YES of the person who opened it logs the phone in.
* The server keeps the name (twelve letters), the small profile photo, what the person has reached, and a fingerprint of the number that
  Telegram has for a person, not the number itself. Photo and name are read again with each login. The other players see both.
  LOG OUT on the last phone takes the photo away.
* Without a bot everything else works as before.

### Good to know

* Oracle may take back free machines that stand idle for a week (processor, network and memory all below 20 %,
  [their rules](https://docs.oracle.com/en-us/iaas/Content/FreeTier/resourceref.htm)). Keep a copy of the
  folder `/var/lib/apex-server` (drivers, photos, progress): with it and the command above, a new machine is ready in minutes.
  Give that copy to nobody: the token of the bot lies in it.
* Another port: `curl … | sudo APEX_PORT=9000 bash`, and `IP:9000` as the address.
* Away with it: `sudo bash install.sh remove`.

## How it works

| | |
|---|---|
| Own car | driven on the phone, so that it answers at once; 30 times a second the phone tells where it is |
| Cars of the others | shown where they are *now*, guessed from the last news (`Net/CarState.cs`, `Follower`) |
| Server | hands on all cars, takes laps and places from the times that the phones send, and throws out what a car cannot do |
| Hole in the network | after 2.5 s a computer takes the wheel; when the phone is back, it gets its car where the computer has brought it. After 30 s it is out of the race |
| Not driving | who has not moved 90 s after GO in a quick race makes room for others; from 60 s on the phone says so |
| Giving up | the car goes off the road, and a quick race counts as lost; the last one left has won |
| QUICK RACE | an open room: starts by itself 15 s after the second person has come, sooner when all are ready; counts for points. People who wait in two rooms are brought together in one, also after a race |
| ROOM | five digits for friends; the host chooses track, laps and sky and starts |
| Who is who | each phone makes up a secret once; the server keeps only its fingerprint, the name, points and best laps. Who logs in with Telegram has them on each phone |
| Work of the machine | with nobody there it looks after its news 25 times a second, in a race 500 times; phones get news of far cars less often than of near ones |

`Net/` and `Core/` are the same files in the game and in the server. When `Wire.cs` changes what is sent, raise `Wire.Version`:
old games are then told to update. When a `circuit.bytes` changes, the server refuses old games by itself. A new circuit
at the end of `Core/Tracks.cs` does not: games that do not know it yet race on the ones they know.

## Working on it

```
dotnet test Server/Tests          # about a minute: whole races, also over a bad line with lost packets
dotnet run --project Server       # a server on this computer
dotnet run --project Server -- robots 3 127.0.0.1
```

GitHub builds and tests it with each push (`.github/workflows/race-server.yml`) and puts it under *Releases*, tag `server`.
