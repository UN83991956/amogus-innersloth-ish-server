<h1>amogus innerslothish server</h1>
yes

tries to replicate how amogus server works like the anticheat

<h2>how to add it in regionInfo</h2>
instead of StaticHttpRegionInfo, we're using StaticRegionInfo, so it avoids http requests like find game by code, host a game or find a game (this one is broken bc innersloth doesn't like it very much with StaticRegionInfo)
<br>
<br>
it should look like this
<br>

```json
{
  "$type": "StaticRegionInfo, Assembly-CSharp",
  "Name": "local server",
  "PingServer": "127.0.0.1",
  "Servers": [
    {
      "Name": "Ip-1",
      "Ip": "127.0.0.1",
      "Port": 22023,
      "UseDtls": false,
      "Players": 69420,
      "ConnectionFailures": 0
    }
  ],
  "TargetServer": null,
  "TranslateName": 0
}
```
