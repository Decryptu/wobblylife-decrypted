#!/usr/bin/env python3
"""End-to-end Archipelago 0.6.8+ 2-player MultiServer WebSocket protocol test.

Generates a real 2-player .archipelago multiworld seed, boots a local MultiServer
on an ephemeral localhost port, connects two WebSocket clients (IslandPlayer and
SpacePlayer), and verifies:
1. RoomInfo & Connected + slot_data with 3D compass coordinates
2. Cross-player item delivery when completing LocationChecks
3. DeathLink Bounce packet relay between players
4. !hint command handling
5. CLIENT_GOAL acknowledgement
"""

from __future__ import annotations

import argparse
import asyncio
import json
import logging
import os
import shutil
import sys
import tempfile
import time
import types
import zipfile
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_AP_DIR = Path(os.environ.get("ARCHIPELAGO_DIR", r"C:\ProgramData\Archipelago"))
DEFAULT_APWORLD = REPO_ROOT / "dist" / "wobbly_life.apworld"


async def connect_slot(ws, slot_name: str, uuid: str) -> dict:
    raw = await asyncio.wait_for(ws.recv(), timeout=5.0)
    packets = json.loads(raw)
    room_info = next(p for p in packets if p.get("cmd") == "RoomInfo")
    assert "Wobbly Life" in room_info.get("games", []), room_info

    await ws.send(
        json.dumps(
            [
                {
                    "cmd": "Connect",
                    "password": "",
                    "game": "Wobbly Life",
                    "name": slot_name,
                    "uuid": uuid,
                    "version": {"major": 0, "minor": 6, "build": 8, "class": "Version"},
                    "items_handling": 7,
                    "tags": ["AP", "DeathLink"],
                    "slot_data": True,
                }
            ]
        )
    )

    for _ in range(6):
        raw = await asyncio.wait_for(ws.recv(), timeout=5.0)
        for pkt in json.loads(raw):
            if pkt.get("cmd") == "Connected":
                return pkt
    raise AssertionError(f"Slot {slot_name} did not receive Connected packet")


async def run_2p_websocket_roundtrip(ap_zip_path: Path) -> None:
    import MultiServer
    import websockets

    ctx = MultiServer.Context(
        host="127.0.0.1",
        port=0,
        server_password="",
        password="",
        location_check_points=100,
        hint_cost=0,
        item_cheat=False,
        compatibility=2,
        log_network=False,
    )
    ctx.load(str(ap_zip_path))

    server = await websockets.serve(
        lambda ws, path="": MultiServer.server(ws, path, ctx),
        "127.0.0.1",
        0,
        ping_interval=None,
    )
    port = server.sockets[0].getsockname()[1]

    try:
        async with websockets.connect(f"ws://127.0.0.1:{port}") as ws1, websockets.connect(
            f"ws://127.0.0.1:{port}"
        ) as ws2:
            c1 = await connect_slot(ws1, "IslandPlayer", "e2e-p1")
            c2 = await connect_slot(ws2, "SpacePlayer", "e2e-p2")

            sd1 = c1["slot_data"]
            sd2 = c2["slot_data"]
            assert sd1["schema_version"] == 1 and sd1["include_space"] is False
            assert sd2["schema_version"] == 1 and sd2["include_space"] is True

            pos_count_p2 = sum(1 for v in sd2["location_guid_map"].values() if "pos" in v and len(v["pos"]) == 3)
            assert pos_count_p2 >= 70, f"Expected >=70 3D compass locations in SpacePlayer, got {pos_count_p2}"

            # 1. IslandPlayer completes 15 checks -> SpacePlayer receives at least 1 cross-player item
            p1_ids = [int(k) for k in list(sd1["location_guid_map"].keys())[:15]]
            await ws1.send(json.dumps([{"cmd": "LocationChecks", "locations": p1_ids}]))

            p2_received = []
            for _ in range(25):
                try:
                    raw = await asyncio.wait_for(ws2.recv(), timeout=1.5)
                except asyncio.TimeoutError:
                    break
                for pkt in json.loads(raw):
                    if pkt.get("cmd") == "ReceivedItems":
                        p2_received.extend(pkt.get("items", []))
                if p2_received:
                    break
            assert len(p2_received) >= 1, "SpacePlayer did not receive any cross-player items from IslandPlayer"

            # 2. DeathLink Bounce relay: IslandPlayer -> SpacePlayer
            await ws1.send(
                json.dumps(
                    [
                        {
                            "cmd": "Bounce",
                            "tags": ["DeathLink"],
                            "data": {
                                "time": time.time(),
                                "source": "IslandPlayer",
                                "cause": "IslandPlayer wobbled too hard.",
                            },
                        }
                    ]
                )
            )

            got_deathlink = False
            for _ in range(15):
                try:
                    raw = await asyncio.wait_for(ws2.recv(), timeout=1.5)
                except asyncio.TimeoutError:
                    break
                for pkt in json.loads(raw):
                    if pkt.get("cmd") == "Bounced" and "DeathLink" in pkt.get("tags", []):
                        got_deathlink = pkt.get("data", {}).get("source") == "IslandPlayer"
                if got_deathlink:
                    break
            assert got_deathlink, "SpacePlayer did not receive relayed DeathLink Bounce"

            # 3. Native LocationScouts with create_as_hint=2 from SpacePlayer
            p2_sample_loc = int(next(iter(sd2["location_guid_map"].keys())))
            await ws2.send(
                json.dumps([{"cmd": "LocationScouts", "locations": [p2_sample_loc], "create_as_hint": 2}])
            )
            got_hint = False
            got_scout = False
            for _ in range(80):
                try:
                    raw = await asyncio.wait_for(ws2.recv(), timeout=1.5)
                except asyncio.TimeoutError:
                    break
                for pkt in json.loads(raw):
                    if pkt.get("cmd") == "LocationInfo":
                        got_scout = True
                    elif pkt.get("cmd") == "PrintJSON" and pkt.get("type") == "Hint":
                        got_hint = True
                if got_hint and got_scout:
                    break
            assert got_scout and got_hint, f"Expected LocationInfo + Hint PrintJSON (scout={got_scout}, hint={got_hint})"

            # 4. Goal completion (CLIENT_GOAL = 30)
            await ws2.send(json.dumps([{"cmd": "StatusUpdate", "status": 30}]))
            goal_acked = False
            for _ in range(40):
                try:
                    raw = await asyncio.wait_for(ws2.recv(), timeout=1.5)
                except asyncio.TimeoutError:
                    break
                for pkt in json.loads(raw):
                    if pkt.get("cmd") == "PrintJSON" and pkt.get("type") == "Goal":
                        goal_acked = True
                if goal_acked:
                    break
            assert goal_acked, "Expected server Goal PrintJSON acknowledgement"

            print(
                f"PASS 2P E2E MultiServer protocol (port={port}, p2_pos_locs={pos_count_p2}, "
                f"cross_items={len(p2_received)}, deathlink=True, hint=True, goal=True)"
            )
    finally:
        server.close()
        await server.wait_closed()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ap-dir", type=Path, default=DEFAULT_AP_DIR)
    parser.add_argument("--apworld", type=Path, default=DEFAULT_APWORLD)
    args = parser.parse_args()

    logging.disable(logging.CRITICAL)
    sys.modules.setdefault("bsdiff4", types.ModuleType("bsdiff4"))
    mu = types.ModuleType("ModuleUpdate")
    mu.update = lambda *a, **k: None
    sys.modules.setdefault("ModuleUpdate", mu)

    lib_dir = args.ap_dir / "lib"
    lib_zip = lib_dir / "library.zip"
    assert lib_zip.is_file(), f"Archipelago library.zip not found at {lib_zip}"
    sys.path.insert(0, str(lib_zip))
    sys.path.insert(0, str(lib_dir))

    with tempfile.TemporaryDirectory() as settings_td:
        import Utils

        Utils.user_path = lambda *parts: str(Path(settings_td, *parts))
        world_dir = Path(settings_td, "worlds")
        world_dir.mkdir()
        shutil.copyfile(args.apworld, world_dir / "wobbly_life.apworld")

        from Generate import main as gen_main
        from Main import main as run_main

        prev_cwd = os.getcwd()
        with tempfile.TemporaryDirectory() as td:
            os.chdir(td)
            try:
                pdir = Path(td) / "players"
                odir = Path(td) / "out"
                pdir.mkdir()
                odir.mkdir()
                (pdir / "IslandPlayer.yaml").write_text(
                    "name: IslandPlayer\n"
                    "game: Wobbly Life\n"
                    "Wobbly Life:\n"
                    "  goal: present_hunt\n"
                    "  include_space: false\n"
                    "  presents_mode: all\n"
                    "  death_link: true\n",
                    encoding="utf-8",
                )
                (pdir / "SpacePlayer.yaml").write_text(
                    "name: SpacePlayer\n"
                    "game: Wobbly Life\n"
                    "Wobbly Life:\n"
                    "  goal: void_boss\n"
                    "  include_space: true\n"
                    "  presents_mode: all\n"
                    "  death_link: true\n",
                    encoding="utf-8",
                )
                gen_args = types.SimpleNamespace(
                    weights_file_path="",
                    sameoptions=False,
                    player_files_path=str(pdir),
                    seed=1211020,
                    multi=2,
                    spoiler=0,
                    outputpath=str(odir),
                    allow_quantity=False,
                    race=False,
                    meta_file_path="",
                    log_level="warning",
                    log_time=False,
                    csv_output=False,
                    plando=None,
                    skip_prog_balancing=False,
                    skip_output=False,
                    spoiler_only=False,
                )
                erargs, rolled_seed = gen_main(gen_args)
                run_main(erargs, rolled_seed)
            finally:
                os.chdir(prev_cwd)

            seed_zip = next(odir.glob("*.zip"))
            ap_file = odir / "seed.archipelago"
            with zipfile.ZipFile(seed_zip) as zf:
                member = next(n for n in zf.namelist() if n.endswith(".archipelago"))
                ap_file.write_bytes(zf.read(member))

            asyncio.run(run_2p_websocket_roundtrip(ap_file))

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
