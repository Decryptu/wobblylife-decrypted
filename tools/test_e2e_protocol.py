#!/usr/bin/env python3
"""End-to-end Archipelago 0.6.8+ MultiServer WebSocket protocol test for wobbly_life.apworld.

Generates a real .archipelago seed, boots a local MultiServer on an ephemeral
localhost port, connects as a WebSocket client simulating the BepInEx mod,
verifies slot_data (including 3D compass coordinates), sends LocationChecks,
receives items/updates, and sends CLIENT_GOAL.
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
import types
import zipfile
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_AP_DIR = Path(os.environ.get("ARCHIPELAGO_DIR", r"C:\ProgramData\Archipelago"))
DEFAULT_APWORLD = REPO_ROOT / "dist" / "wobbly_life.apworld"


async def run_websocket_roundtrip(ap_zip_path: Path) -> None:
    import MultiServer
    import websockets

    ctx = MultiServer.Context(
        host="127.0.0.1",
        port=0,
        server_password="",
        password="",
        location_check_points=1,
        hint_cost=10,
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
        async with websockets.connect(f"ws://127.0.0.1:{port}") as ws:
            # 1. RoomInfo
            raw = await asyncio.wait_for(ws.recv(), timeout=5.0)
            packets = json.loads(raw)
            room_info = next(p for p in packets if p.get("cmd") == "RoomInfo")
            assert "Wobbly Life" in room_info.get("games", []), room_info

            # 2. Connect (simulating BepInEx mod login)
            await ws.send(
                json.dumps(
                    [
                        {
                            "cmd": "Connect",
                            "password": "",
                            "game": "Wobbly Life",
                            "name": "WobblyE2E",
                            "uuid": "e2e-test-client-001",
                            "version": {"major": 0, "minor": 6, "build": 8, "class": "Version"},
                            "items_handling": 7,
                            "tags": ["AP"],
                            "slot_data": True,
                        }
                    ]
                )
            )

            connected = None
            received_items = []
            for _ in range(5):
                raw = await asyncio.wait_for(ws.recv(), timeout=5.0)
                for pkt in json.loads(raw):
                    if pkt.get("cmd") == "Connected":
                        connected = pkt
                    elif pkt.get("cmd") == "ReceivedItems":
                        received_items.extend(pkt.get("items", []))
                if connected is not None:
                    break

            assert connected is not None, "Did not receive Connected packet"
            slot_data = connected["slot_data"]
            assert slot_data["schema_version"] == 1
            assert slot_data["include_space"] is True
            loc_map = slot_data["location_guid_map"]
            assert len(loc_map) > 100, len(loc_map)

            # Verify 3D coordinates are present for job/house compass entries
            with_pos = [v for v in loc_map.values() if "pos" in v and len(v["pos"]) == 3]
            assert len(with_pos) >= 30, f"Expected >=30 locations with 3D pos, got {len(with_pos)}"

            # 3. Send 5 real LocationChecks
            sample_ids = [int(k) for k in list(loc_map.keys())[:5]]
            await ws.send(json.dumps([{"cmd": "LocationChecks", "locations": sample_ids}]))

            got_check_ack = False
            for _ in range(10):
                try:
                    raw = await asyncio.wait_for(ws.recv(), timeout=2.0)
                except asyncio.TimeoutError:
                    break
                for pkt in json.loads(raw):
                    if pkt.get("cmd") == "RoomUpdate" and set(sample_ids).issubset(
                        set(pkt.get("checked_locations", []))
                    ):
                        got_check_ack = True
                    elif pkt.get("cmd") == "ReceivedItems":
                        received_items.extend(pkt.get("items", []))
                if got_check_ack and received_items:
                    break

            assert len(received_items) >= 1, "Expected at least 1 ReceivedItems after completing checks"

            # 4. Send CLIENT_GOAL (StatusUpdate status=30)
            await ws.send(json.dumps([{"cmd": "StatusUpdate", "status": 30}]))

            goal_acked = False
            for _ in range(8):
                try:
                    raw = await asyncio.wait_for(ws.recv(), timeout=2.0)
                except asyncio.TimeoutError:
                    break
                for pkt in json.loads(raw):
                    if pkt.get("cmd") == "PrintJSON" and pkt.get("type") == "Goal":
                        goal_acked = True
                if goal_acked:
                    break

            assert goal_acked, "Expected server Goal PrintJSON acknowledgement"
            print(
                f"PASS E2E MultiServer protocol (port={port}, locs={len(loc_map)}, "
                f"pos_locs={len(with_pos)}, received_items={len(received_items)}, goal_acked=True)"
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
                (pdir / "WobblyE2E.yaml").write_text(
                    "name: WobblyE2E\n"
                    "game: Wobbly Life\n"
                    "Wobbly Life:\n"
                    "  goal: void_boss\n"
                    "  include_space: true\n"
                    "  presents_mode: milestones\n"
                    "  museum_mode: collections_only\n"
                    "  jobs_mode: unique_jobs\n"
                    "  houses_mode: affordable\n",
                    encoding="utf-8",
                )
                gen_args = types.SimpleNamespace(
                    weights_file_path="",
                    sameoptions=False,
                    player_files_path=str(pdir),
                    seed=1211020,
                    multi=1,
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

            asyncio.run(run_websocket_roundtrip(ap_file))

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
