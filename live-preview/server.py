#!/usr/bin/env python3
"""
Cross-platform HTTP host for the NH44 Living World Corridor Monitor.

Loads the compiled Blood native library directly via ctypes:
  - macOS:   libnh44_sim.dylib
  - Linux:   libnh44_sim.so
  - Windows: nh44_sim.dll

Uses single-threaded HTTPServer so every Blood FFI call runs on the exact thread
registered with blood_thread_enter(). Serves the exact same API as server.ps1.

Usage:
  python3 live-preview/server.py --port 4444 --npc-count 1200
  python3 live-preview/server.py --selftest-abi
"""

from __future__ import annotations

import argparse
import ctypes
import http.server
import json
import os
import platform
import struct
import sys
import time
import urllib.parse
from pathlib import Path
from typing import List, Optional, Tuple

SCRIPT_DIR = Path(__file__).resolve().parent
REPO_ROOT = SCRIPT_DIR.parent

NN_IN = 64
NN_H1 = 64
NN_H2 = 32
NN_OUT = 24
NN_TOTAL_PARAMS = 7032

CITY_NAMES = [
    "Delhi", "Gurugram", "Noida", "Sonipat", "Murthal", "Panipat",
    "Karnal", "Kurukshetra", "Ambala", "Chandigarh", "Mohali", "Panchkula",
]

NN_ACTION_NAMES = [
    "Idle", "Walk", "Work", "Rest", "Eat", "Shop",
    "Greet", "Converse", "Assist", "Avoid", "Follow", "Report",
    "Investigate", "Flee", "Hide", "Defend", "Attack", "Surrender",
    "Observe Anomaly", "Approach Structure", "Retreat (Magic)",
    "Seek Protection", "Use Ability", "Explore Dungeon",
]


class NpcState(ctypes.Structure):
    _fields_ = [
        ("id", ctypes.c_uint32),
        ("age", ctypes.c_uint32),
        ("home_city", ctypes.c_uint32),
        ("work_city", ctypes.c_uint32),
        ("occupation", ctypes.c_uint32),
        ("activity", ctypes.c_uint32),
        ("employed", ctypes.c_uint32),
        ("owns_car", ctypes.c_uint32),
        ("goal", ctypes.c_uint32),
        ("reserved", ctypes.c_uint32),
        ("monthly_salary_inr", ctypes.c_int64),
        ("bank_balance_inr", ctypes.c_int64),
        ("monthly_rent_inr", ctypes.c_int64),
        ("happiness", ctypes.c_float),
        ("energy", ctypes.c_float),
        ("hunger", ctypes.c_float),
        ("pos_x", ctypes.c_float),
        ("pos_z", ctypes.c_float),
        ("target_x", ctypes.c_float),
        ("target_z", ctypes.c_float),
        ("speed_mps", ctypes.c_float),
    ]


class PolicyState(ctypes.Structure):
    _fields_ = [
        ("fuel_price_mult", ctypes.c_float),
        ("property_price_mult", ctypes.c_float),
        ("expressway_speed_mult", ctypes.c_float),
        ("karnal_it_park", ctypes.c_uint32),
        ("recession_active", ctypes.c_uint32),
        ("reserved", ctypes.c_uint32),
    ]


class WorldSummary(ctypes.Structure):
    _fields_ = [
        ("minute_of_day", ctypes.c_uint32),
        ("day", ctypes.c_uint32),
        ("npc_count", ctypes.c_uint32),
        ("employed_count", ctypes.c_uint32),
        ("commuting_count", ctypes.c_uint32),
        ("car_owners", ctypes.c_uint32),
        ("karnal_residents", ctypes.c_uint32),
        ("karnal_workers", ctypes.c_uint32),
        ("avg_happiness", ctypes.c_float),
        ("reserved", ctypes.c_float),
        ("avg_bank_balance_inr", ctypes.c_int64),
    ]


def verify_struct_sizes() -> None:
    assert ctypes.sizeof(NpcState) == 96, f"NpcState expected 96B, got {ctypes.sizeof(NpcState)}B"
    assert ctypes.sizeof(PolicyState) == 24, f"PolicyState expected 24B, got {ctypes.sizeof(PolicyState)}B"
    assert ctypes.sizeof(WorldSummary) == 48, f"WorldSummary expected 48B, got {ctypes.sizeof(WorldSummary)}B"


def native_lib_filename() -> str:
    system = platform.system()
    if system == "Darwin":
        return "libnh44_sim.dylib"
    if system == "Windows":
        return "nh44_sim.dll"
    return "libnh44_sim.so"


def discover_lib_path(explicit: Optional[str]) -> Path:
    if explicit:
        p = Path(explicit).expanduser().resolve()
        if not p.is_file():
            raise FileNotFoundError(f"Library not found: {p}")
        return p

    fname = native_lib_filename()
    candidates = [
        REPO_ROOT / "nh44-sim" / "dist" / fname,
        REPO_ROOT / "NH44" / "Assets" / "Plugins" / "macOS" / fname,
        REPO_ROOT / "NH44" / "Assets" / "Plugins" / "Linux" / fname,
        REPO_ROOT / "NH44" / "Assets" / "Plugins" / "x86_64" / fname,
    ]
    for c in candidates:
        if c.is_file():
            return c.resolve()

    system = platform.system()
    out_flag = f"dist\\{fname}" if system == "Windows" else f"dist/{fname}"
    raise FileNotFoundError(
        f"Could not find {fname} for {system} ({platform.machine()}).\n"
        f"Searched:\n" + "\n".join(f"  - {c}" for c in candidates) + "\n\n"
        f"Build it from Blood source:\n"
        f"  cd nh44-sim\n"
        f"  blood test && blood check\n"
        f"  blood build nh44_sim --emit cdylib --emit-header dist/nh44_sim.h -o {out_flag}\n"
        f"Or pass --lib /path/to/{fname}."
    )


def discover_weights_path(explicit: Optional[str]) -> Optional[Path]:
    if explicit:
        p = Path(explicit).expanduser().resolve()
        return p if p.is_file() else None
    for c in (
        REPO_ROOT / "NH44" / "Assets" / "StreamingAssets" / "nh44_mlp_weights.bin",
        REPO_ROOT / "training" / "nh44_mlp_weights.bin",
    ):
        if c.is_file():
            return c.resolve()
    return None


def clamp01(v: float) -> float:
    return 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)


class Nh44BloodHost:
    def __init__(self, lib_path: Path, weights_path: Optional[Path], npc_count: int, seed: int = 42) -> None:
        verify_struct_sizes()
        if npc_count < 1:
            raise ValueError("npc_count must be >= 1")
        self.lib_path = lib_path
        self.weights_path = weights_path
        self.npc_count = npc_count
        self.seed = seed
        self.lib = ctypes.CDLL(str(lib_path))
        self._bind_symbols()

        rc = self.lib.blood_thread_enter()
        if rc != 0:
            raise RuntimeError(f"blood_thread_enter failed with code {rc}")
        self._entered = True

        self.abi = int(self.lib.nh44_abi_version())
        self.has_extract = hasattr(self.lib, "nh44_extract_npc_features")
        if self.has_extract:
            self.lib.nh44_extract_npc_features.argtypes = [
                ctypes.POINTER(NpcState), ctypes.POINTER(PolicyState),
                ctypes.c_float, ctypes.c_float, ctypes.c_float, ctypes.c_float,
                ctypes.POINTER(ctypes.c_float), ctypes.c_size_t,
            ]
            self.lib.nh44_extract_npc_features.restype = ctypes.c_uint32

        self._nn_param_count = int(self.lib.nh44_neural_param_count())
        w_len = max(self._nn_param_count, NN_TOTAL_PARAMS)
        self._w_len = w_len
        self._nn_weights = (ctypes.c_float * w_len)()
        self._nn_features = (ctypes.c_float * NN_IN)()
        self._nn_h1 = (ctypes.c_float * NN_H1)()
        self._nn_h2 = (ctypes.c_float * NN_H2)()
        self._nn_logits = (ctypes.c_float * NN_OUT)()
        self._nn_probs = (ctypes.c_float * NN_OUT)()
        self._nn_source = self._load_weights(weights_path)

        self._nn_override = False
        self._nn_threat = 0.05
        self._nn_anomaly = 0.05
        self._nn_curiosity = 0.50
        self._nn_courage = 0.45
        self._nn_distance = 18.0
        self._nn_important = 0

        self.policy = PolicyState()
        self.npcs = (NpcState * npc_count)()
        self.day = 1
        self.minute = 495.0
        self.last_tick_ms = 0.0
        self.last_summary = WorldSummary()
        self.cities_json = self._build_cities_json()
        self.reset()

    def _bind_symbols(self) -> None:
        lib = self.lib
        lib.blood_thread_enter.argtypes = []
        lib.blood_thread_enter.restype = ctypes.c_int
        lib.blood_thread_leave.argtypes = []
        lib.blood_thread_leave.restype = None
        lib.nh44_abi_version.argtypes = []
        lib.nh44_abi_version.restype = ctypes.c_uint32
        lib.nh44_city_coord_x.argtypes = [ctypes.c_uint32]
        lib.nh44_city_coord_x.restype = ctypes.c_float
        lib.nh44_city_coord_z.argtypes = [ctypes.c_uint32]
        lib.nh44_city_coord_z.restype = ctypes.c_float
        lib.nh44_default_policy.argtypes = [ctypes.POINTER(PolicyState)]
        lib.nh44_default_policy.restype = None
        lib.nh44_init_npcs.argtypes = [ctypes.POINTER(NpcState), ctypes.c_size_t, ctypes.c_uint64]
        lib.nh44_init_npcs.restype = ctypes.c_uint32
        lib.nh44_step_npcs.argtypes = [
            ctypes.POINTER(NpcState), ctypes.c_size_t,
            ctypes.POINTER(PolicyState),
            ctypes.c_uint32, ctypes.c_uint32, ctypes.c_float,
        ]
        lib.nh44_step_npcs.restype = WorldSummary
        lib.nh44_neural_param_count.argtypes = []
        lib.nh44_neural_param_count.restype = ctypes.c_uint32
        lib.nh44_nlod_tier.argtypes = [ctypes.c_float, ctypes.c_uint32]
        lib.nh44_nlod_tier.restype = ctypes.c_uint32
        lib.nh44_neural_init_baseline_weights.argtypes = [ctypes.POINTER(ctypes.c_float), ctypes.c_size_t]
        lib.nh44_neural_init_baseline_weights.restype = ctypes.c_uint32
        lib.nh44_neural_infer_single.argtypes = [
            ctypes.POINTER(ctypes.c_float), ctypes.c_size_t,
            ctypes.POINTER(ctypes.c_float), ctypes.c_size_t,
            ctypes.POINTER(ctypes.c_float), ctypes.c_size_t,
            ctypes.POINTER(ctypes.c_float), ctypes.c_size_t,
            ctypes.POINTER(ctypes.c_float), ctypes.c_size_t,
            ctypes.POINTER(ctypes.c_float), ctypes.c_size_t,
        ]
        lib.nh44_neural_infer_single.restype = ctypes.c_uint32

    def _load_weights(self, path: Optional[Path]) -> str:
        if path and path.is_file():
            raw = path.read_bytes()
            if len(raw) == self._w_len * 4:
                vals = struct.unpack(f"<{self._w_len}f", raw)
                for i, v in enumerate(vals):
                    self._nn_weights[i] = v
                return "trained"
        self.lib.nh44_neural_init_baseline_weights(self._nn_weights, self._w_len)
        return "baseline"

    def _build_cities_json(self) -> bytes:
        cities = [
            {
                "id": i,
                "name": name,
                "x": round(float(self.lib.nh44_city_coord_x(i)), 1),
                "z": round(float(self.lib.nh44_city_coord_z(i)), 1),
            }
            for i, name in enumerate(CITY_NAMES)
        ]
        return json.dumps(cities).encode("utf-8")

    def reset(self) -> None:
        self.lib.nh44_default_policy(ctypes.byref(self.policy))
        self.lib.nh44_init_npcs(self.npcs, self.npc_count, self.seed)
        self.day = 1
        self.minute = 495.0
        self.last_summary = self.lib.nh44_step_npcs(
            self.npcs, self.npc_count, ctypes.byref(self.policy),
            self.day, int(self.minute), ctypes.c_float(0.5),
        )

    def set_policy(self, fuel: float, prop: float, speed: float, karnal_it: int, recession: int) -> None:
        self.policy.fuel_price_mult = fuel
        self.policy.property_price_mult = prop
        self.policy.expressway_speed_mult = speed
        self.policy.karnal_it_park = 1 if karnal_it else 0
        self.policy.recession_active = 1 if recession else 0

    def set_neural_lab(
        self, use_override: bool, threat: float, anomaly: float,
        curiosity: float, courage: float, dist: float, important: int,
    ) -> None:
        self._nn_override = use_override
        self._nn_threat = clamp01(threat)
        self._nn_anomaly = clamp01(anomaly)
        self._nn_curiosity = clamp01(curiosity)
        self._nn_courage = clamp01(courage)
        self._nn_distance = max(0.0, dist)
        self._nn_important = 1 if important else 0

    def _build_neural_payload(self, a: NpcState) -> dict:
        if self.has_extract:
            t_ovr = self._nn_threat if self._nn_override else -1.0
            a_ovr = self._nn_anomaly if self._nn_override else -1.0
            c_ovr = self._nn_curiosity if self._nn_override else -1.0
            self.lib.nh44_extract_npc_features(
                ctypes.byref(a), ctypes.byref(self.policy),
                ctypes.c_float(t_ovr), ctypes.c_float(a_ovr),
                ctypes.c_float(c_ovr), ctypes.c_float(self._nn_courage),
                self._nn_features, NN_IN,
            )
        else:
            for i in range(NN_IN):
                self._nn_features[i] = 0.0
            self._nn_features[0] = clamp01(a.hunger / 100.0)
            self._nn_features[1] = clamp01(1.0 - a.energy / 100.0)
            self._nn_features[2] = 0.90
            self._nn_features[8] = clamp01(self._nn_threat * 0.95) if self._nn_override else (0.35 if self.policy.recession_active else 0.05)
            self._nn_features[10] = clamp01(a.happiness / 100.0)
            self._nn_features[11] = self._nn_curiosity if self._nn_override else 0.50
            self._nn_features[16] = 0.15
            self._nn_features[17] = 0.65
            self._nn_features[18] = clamp01(self._nn_courage)
            self._nn_features[19] = 0.60
            self._nn_features[24] = self._nn_threat if self._nn_override else (0.30 if self.policy.recession_active else 0.05)
            sal = max(1.0, float(a.monthly_salary_inr))
            self._nn_features[44] = clamp01((a.monthly_rent_inr * self.policy.property_price_mult) / sal + (0.45 if a.bank_balance_inr < 100000 else 0.10))
            self._nn_features[50] = self._nn_anomaly if self._nn_override else 0.05
            self._nn_features[51] = self._nn_anomaly * 0.30 if self._nn_override else 0.0
            self._nn_features[58] = 0.70 if a.activity == 2 else 0.30

        tier = int(self.lib.nh44_nlod_tier(ctypes.c_float(self._nn_distance), self._nn_important))
        t0 = time.perf_counter()
        action = int(self.lib.nh44_neural_infer_single(
            self._nn_features, NN_IN,
            self._nn_weights, self._w_len,
            self._nn_h1, NN_H1,
            self._nn_h2, NN_H2,
            self._nn_logits, NN_OUT,
            self._nn_probs, NN_OUT,
        ))
        infer_us = (time.perf_counter() - t0) * 1_000_000.0
        probs = [(i, NN_ACTION_NAMES[i], float(self._nn_probs[i])) for i in range(NN_OUT)]
        probs.sort(key=lambda item: item[2], reverse=True)
        return {
            "params": self._nn_param_count,
            "source": self._nn_source,
            "action": action,
            "actionName": NN_ACTION_NAMES[action] if action < len(NN_ACTION_NAMES) else "Unknown",
            "nlod": tier,
            "dist": round(self._nn_distance),
            "important": self._nn_important,
            "override": self._nn_override,
            "inferUs": round(infer_us, 1),
            "top": [[i, name, round(p, 4)] for i, name, p in probs[:5]],
        }

    def step_and_serialize(self, dt_minutes: float, advance: bool) -> bytes:
        if advance and dt_minutes > 0.0:
            self.minute += dt_minutes
            crossed = False
            if self.minute >= 1440.0:
                self.minute -= 1440.0
                self.day += 1
                crossed = True
            step_min = int(self.minute)
            t0 = time.perf_counter()
            if crossed and step_min != 0:
                self.lib.nh44_step_npcs(
                    self.npcs, self.npc_count, ctypes.byref(self.policy),
                    self.day, 0, ctypes.c_float(1.0),
                )
            self.last_summary = self.lib.nh44_step_npcs(
                self.npcs, self.npc_count, ctypes.byref(self.policy),
                self.day, step_min, ctypes.c_float(dt_minutes),
            )
            self.last_tick_ms = (time.perf_counter() - t0) * 1000.0

        a = self.npcs[0]
        s = self.last_summary
        p = self.policy
        payload = {
            "day": self.day,
            "minute": round(self.minute, 1),
            "tickMs": round(self.last_tick_ms, 3),
            "abi": self.abi,
            "summary": {
                "count": s.npc_count,
                "employed": s.employed_count,
                "commuting": s.commuting_count,
                "cars": s.car_owners,
                "karnalRes": s.karnal_residents,
                "karnalWork": s.karnal_workers,
                "avgHappy": round(float(s.avg_happiness), 1),
                "avgBank": s.avg_bank_balance_inr,
            },
            "policy": {
                "fuel": round(float(p.fuel_price_mult), 2),
                "prop": round(float(p.property_price_mult), 2),
                "speed": round(float(p.expressway_speed_mult), 2),
                "karnalIt": p.karnal_it_park,
                "recession": p.recession_active,
            },
            "arjun": {
                "id": a.id, "age": a.age, "home": a.home_city, "work": a.work_city,
                "occ": a.occupation, "act": a.activity, "emp": a.employed, "car": a.owns_car,
                "sal": a.monthly_salary_inr, "bank": a.bank_balance_inr, "rent": a.monthly_rent_inr,
                "happy": round(float(a.happiness), 1), "energy": round(float(a.energy), 1),
                "hunger": round(float(a.hunger), 1),
                "x": round(float(a.pos_x), 1), "z": round(float(a.pos_z), 1),
            },
            "neural": self._build_neural_payload(a),
            "npcs": [
                [
                    n.id, round(float(n.pos_x), 1), round(float(n.pos_z), 1),
                    n.activity, n.home_city, n.work_city, n.owns_car, n.employed,
                    round(float(n.happiness)), n.bank_balance_inr, n.monthly_salary_inr,
                    n.age, n.occupation,
                ]
                for n in self.npcs
            ],
        }
        return json.dumps(payload, separators=(",", ":")).encode("utf-8")

    def close(self) -> None:
        if getattr(self, "_entered", False):
            self.lib.blood_thread_leave()
            self._entered = False


def make_handler(host: Nh44BloodHost, html_path: Path):
    def qfloat(qs: dict, key: str, default: float) -> float:
        try:
            return float(qs.get(key, [default])[0])
        except (ValueError, TypeError):
            return default

    class Handler(http.server.BaseHTTPRequestHandler):
        def _send(self, code: int, content_type: str, body: bytes) -> None:
            self.send_response(code)
            self.send_header("Content-Type", content_type)
            self.send_header("Cache-Control", "no-store")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

        def do_GET(self) -> None:  # noqa: N802
            parsed = urllib.parse.urlparse(self.path)
            path = parsed.path
            qs = urllib.parse.parse_qs(parsed.query)
            try:
                if path in ("/", "/index.html"):
                    self._send(200, "text/html; charset=utf-8", html_path.read_bytes())
                elif path == "/api/cities":
                    self._send(200, "application/json; charset=utf-8", host.cities_json)
                elif path == "/api/tick":
                    dt = qfloat(qs, "dt", 2.0)
                    advance = qs.get("advance", ["1"])[0] != "0"
                    self._send(200, "application/json; charset=utf-8", host.step_and_serialize(dt, advance))
                elif path == "/api/policy":
                    host.set_policy(
                        qfloat(qs, "fuel", 1.0),
                        qfloat(qs, "prop", 1.0),
                        qfloat(qs, "speed", 1.0),
                        1 if qs.get("karnalIt", ["0"])[0] == "1" else 0,
                        1 if qs.get("recession", ["0"])[0] == "1" else 0,
                    )
                    self._send(200, "application/json; charset=utf-8", b'{"ok":true}')
                elif path == "/api/neural":
                    use_ovr = qs.get("live", ["0"])[0] != "1"
                    host.set_neural_lab(
                        use_ovr,
                        qfloat(qs, "threat", 0.05),
                        qfloat(qs, "anomaly", 0.05),
                        qfloat(qs, "curiosity", 0.50),
                        qfloat(qs, "courage", 0.45),
                        qfloat(qs, "dist", 18.0),
                        1 if qs.get("important", ["0"])[0] == "1" else 0,
                    )
                    self._send(200, "application/json; charset=utf-8", b'{"ok":true}')
                elif path == "/api/reset":
                    host.reset()
                    self._send(200, "application/json; charset=utf-8", b'{"ok":true}')
                else:
                    self._send(404, "text/plain; charset=utf-8", b"Not found")
            except Exception as exc:  # pragma: no cover
                self._send(500, "application/json; charset=utf-8", json.dumps({"error": str(exc)}).encode("utf-8"))

        def log_message(self, format: str, *args) -> None:  # quiet polling logs
            return

    return Handler


def main() -> int:
    parser = argparse.ArgumentParser(description="Cross-platform NH44 Blood live-preview server.")
    parser.add_argument("--port", type=int, default=4444)
    parser.add_argument("--npc-count", type=int, default=1200)
    parser.add_argument("--lib", default=None, help="Path to libnh44_sim.dylib / .so / nh44_sim.dll")
    parser.add_argument("--weights", default=None, help="Path to nh44_mlp_weights.bin")
    parser.add_argument("--selftest-abi", action="store_true", help="Verify ctypes struct sizes and exit")
    args = parser.parse_args()

    verify_struct_sizes()
    if args.selftest_abi:
        print(
            f"ABI struct sizes OK: NpcState={ctypes.sizeof(NpcState)}B, "
            f"PolicyState={ctypes.sizeof(PolicyState)}B, WorldSummary={ctypes.sizeof(WorldSummary)}B"
        )
        return 0

    try:
        lib_path = discover_lib_path(args.lib)
    except FileNotFoundError as exc:
        print(str(exc), file=sys.stderr)
        return 1

    weights_path = discover_weights_path(args.weights)
    host = Nh44BloodHost(lib_path, weights_path, args.npc_count, seed=42)
    html_path = SCRIPT_DIR / "index.html"
    server = http.server.HTTPServer(("127.0.0.1", args.port), make_handler(host, html_path))
    print(
        f"NH44 live Blood simulation preview running at http://localhost:{args.port}/ "
        f"({args.npc_count} NPCs, lib={lib_path.name}, weights={host._nn_source}, "
        f"feature_extract={'Blood' if host.has_extract else 'host-fallback'})"
    )
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
        host.close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
