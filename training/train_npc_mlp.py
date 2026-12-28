#!/usr/bin/env python3
"""
Train and export NH44's compact NPC neural MLP (64 -> 64 ReLU -> 32 ReLU -> 24 logits).

Memory layout matches nh44-sim/neural.blood exactly (7,032 little-endian float32 = 28,128 bytes):
  W1: [0..4096)    shape (64, 64), row-major [h1 * 64 + in]
  B1: [4096..4160) shape (64,)
  W2: [4160..6208) shape (32, 64), row-major [h2 * 64 + h1]
  B2: [6208..6240) shape (32,)
  W3: [6240..7008) shape (24, 32), row-major [out * 32 + h2]
  B3: [7008..7032) shape (24,)

Usage:
  python3 training/train_npc_mlp.py --out training/nh44_mlp_weights.bin
  python3 training/train_npc_mlp.py --verify-only training/nh44_mlp_weights.bin

Uses PyTorch automatically if installed; otherwise falls back to a fast pure-Python trainer
(zero external dependencies). Copy the exported .bin to
NH44/Assets/StreamingAssets/nh44_mlp_weights.bin to load it directly inside Unity.
"""

from __future__ import annotations

import argparse
import math
import os
import random
import struct
import sys
from typing import List, Sequence, Tuple

NN_IN = 64
NN_H1 = 64
NN_H2 = 32
NN_OUT = 24

W1_OFF = 0
B1_OFF = 4096
W2_OFF = 4160
B2_OFF = 6208
W3_OFF = 6240
B3_OFF = 7008
TOTAL_PARAMS = 7032

ACTION_NAMES = [
    "Idle", "Walk", "Work", "Rest", "Eat", "Shop",
    "Greet", "Converse", "Assist", "Avoid", "Follow", "Report",
    "Investigate", "Flee", "Hide", "Defend", "Attack", "Surrender",
    "ObserveAnomaly", "ApproachStructure", "RetreatMagic",
    "SeekProtection", "UseAbility", "ExploreDungeon",
]

# Input indices matching nh44-sim/neural.blood
IDX_HUNGER = 0
IDX_FATIGUE = 1
IDX_HEALTH = 2
IDX_FEAR = 8
IDX_ANGER = 9
IDX_HAPPINESS = 10
IDX_CURIOSITY = 11
IDX_AGGRESSION = 16
IDX_EMPATHY = 17
IDX_COURAGE = 18
IDX_SOCIAL_TRUST = 19
IDX_THREAT = 24
IDX_CROWD = 25
IDX_ANOMALY_PROX = 26
IDX_FIN_PRESSURE = 44
IDX_MAGIC_ENERGY = 50
IDX_CORRUPTION = 51
IDX_GOAL_URGENCY = 58


def make_base_features(rng: random.Random) -> List[float]:
    f = [0.0] * NN_IN
    f[IDX_HUNGER] = rng.uniform(0.0, 0.35)
    f[IDX_FATIGUE] = rng.uniform(0.0, 0.35)
    f[IDX_HEALTH] = rng.uniform(0.65, 1.0)
    f[IDX_FEAR] = rng.uniform(0.0, 0.2)
    f[IDX_ANGER] = rng.uniform(0.0, 0.2)
    f[IDX_HAPPINESS] = rng.uniform(0.35, 0.9)
    f[IDX_CURIOSITY] = rng.uniform(0.05, 0.35)
    f[IDX_AGGRESSION] = rng.uniform(0.0, 0.25)
    f[IDX_EMPATHY] = rng.uniform(0.1, 0.45)
    f[IDX_COURAGE] = rng.uniform(0.1, 0.45)
    f[IDX_SOCIAL_TRUST] = rng.uniform(0.1, 0.45)
    f[IDX_THREAT] = rng.uniform(0.0, 0.15)
    f[IDX_CROWD] = rng.uniform(0.0, 0.6)
    f[IDX_ANOMALY_PROX] = rng.uniform(0.0, 0.1)
    f[IDX_FIN_PRESSURE] = rng.uniform(0.0, 0.3)
    f[IDX_MAGIC_ENERGY] = rng.uniform(0.0, 0.1)
    f[IDX_CORRUPTION] = rng.uniform(0.0, 0.1)
    f[IDX_GOAL_URGENCY] = rng.uniform(0.0, 0.35)
    return f


def make_sample(label: int, rng: random.Random) -> Tuple[List[float], int]:
    """Generate a synthetic observation vector for key NH-44 NPC behavioral classes."""
    f = make_base_features(rng)
    if label == 0:  # Idle (calm baseline)
        f[IDX_HUNGER] = rng.uniform(0.0, 0.2)
        f[IDX_FATIGUE] = rng.uniform(0.0, 0.2)
        f[IDX_FIN_PRESSURE] = rng.uniform(0.0, 0.2)
        f[IDX_THREAT] = rng.uniform(0.0, 0.08)
        f[IDX_CURIOSITY] = rng.uniform(0.0, 0.2)
        f[IDX_MAGIC_ENERGY] = rng.uniform(0.0, 0.08)
    elif label == 2:  # Work
        f[IDX_FIN_PRESSURE] = rng.uniform(0.65, 1.0)
        f[IDX_GOAL_URGENCY] = rng.uniform(0.55, 1.0)
        f[IDX_THREAT] = rng.uniform(0.0, 0.15)
    elif label == 3:  # Rest
        f[IDX_FATIGUE] = rng.uniform(0.7, 1.0)
        f[IDX_HUNGER] = rng.uniform(0.0, 0.35)
        f[IDX_THREAT] = rng.uniform(0.0, 0.15)
    elif label == 4:  # Eat
        f[IDX_HUNGER] = rng.uniform(0.7, 1.0)
        f[IDX_FATIGUE] = rng.uniform(0.0, 0.35)
        f[IDX_THREAT] = rng.uniform(0.0, 0.15)
    elif label == 8:  # Assist
        f[IDX_EMPATHY] = rng.uniform(0.7, 1.0)
        f[IDX_SOCIAL_TRUST] = rng.uniform(0.7, 1.0)
        f[IDX_AGGRESSION] = rng.uniform(0.0, 0.2)
        f[IDX_THREAT] = rng.uniform(0.0, 0.2)
    elif label == 13:  # Flee
        f[IDX_THREAT] = rng.uniform(0.7, 1.0)
        f[IDX_FEAR] = rng.uniform(0.65, 1.0)
        f[IDX_COURAGE] = rng.uniform(0.0, 0.25)
        f[IDX_AGGRESSION] = rng.uniform(0.0, 0.25)
    elif label == 15:  # Defend
        f[IDX_THREAT] = rng.uniform(0.65, 1.0)
        f[IDX_COURAGE] = rng.uniform(0.75, 1.0)
        f[IDX_FEAR] = rng.uniform(0.0, 0.25)
        f[IDX_AGGRESSION] = rng.uniform(0.0, 0.35)
    elif label == 16:  # Attack
        f[IDX_THREAT] = rng.uniform(0.6, 1.0)
        f[IDX_AGGRESSION] = rng.uniform(0.75, 1.0)
        f[IDX_EMPATHY] = rng.uniform(0.0, 0.2)
        f[IDX_FEAR] = rng.uniform(0.0, 0.2)
    elif label == 18:  # ObserveAnomaly
        f[IDX_CURIOSITY] = rng.uniform(0.72, 1.0)
        f[IDX_MAGIC_ENERGY] = rng.uniform(0.68, 1.0)
        f[IDX_CORRUPTION] = rng.uniform(0.0, 0.22)
        f[IDX_THREAT] = rng.uniform(0.0, 0.15)
        f[IDX_COURAGE] = rng.uniform(0.0, 0.45)
    elif label == 20:  # RetreatMagic
        f[IDX_MAGIC_ENERGY] = rng.uniform(0.65, 1.0)
        f[IDX_CORRUPTION] = rng.uniform(0.72, 1.0)
        f[IDX_COURAGE] = rng.uniform(0.0, 0.25)
        f[IDX_CURIOSITY] = rng.uniform(0.0, 0.3)
    elif label == 23:  # ExploreDungeon
        f[IDX_CURIOSITY] = rng.uniform(0.75, 1.0)
        f[IDX_MAGIC_ENERGY] = rng.uniform(0.65, 1.0)
        f[IDX_COURAGE] = rng.uniform(0.72, 1.0)
        f[IDX_CORRUPTION] = rng.uniform(0.0, 0.25)
        f[IDX_THREAT] = rng.uniform(0.0, 0.2)
    return f, label


ACTIVE_CLASSES = [0, 2, 3, 4, 8, 13, 15, 16, 18, 20, 23]


def build_dataset(per_class: int, seed: int) -> List[Tuple[List[float], int]]:
    rng = random.Random(seed)
    data = [make_sample(cls, rng) for cls in ACTIVE_CLASSES for _ in range(per_class)]
    rng.shuffle(data)
    return data


def exp_approx(x: float) -> float:
    """Matches exp_approx in nh44-sim/neural.blood."""
    c = -12.0 if x < -12.0 else (12.0 if x > 12.0 else x)
    t = 1.0 + c / 16.0
    t2 = t * t
    t4 = t2 * t2
    t8 = t4 * t4
    return t8 * t8


def infer_blood_exact(features: Sequence[float], weights: Sequence[float]) -> Tuple[int, List[float]]:
    """Exact replica of nh44_neural_infer_single from nh44-sim/neural.blood."""
    h1 = [0.0] * NN_H1
    for j in range(NN_H1):
        s = weights[B1_OFF + j]
        row = W1_OFF + j * NN_IN
        for i in range(NN_IN):
            s += weights[row + i] * features[i]
        h1[j] = s if s > 0.0 else 0.0

    h2 = [0.0] * NN_H2
    for j in range(NN_H2):
        s = weights[B2_OFF + j]
        row = W2_OFF + j * NN_H1
        for i in range(NN_H1):
            s += weights[row + i] * h1[i]
        h2[j] = s if s > 0.0 else 0.0

    logits = [0.0] * NN_OUT
    max_l = -1e9
    best = 0
    for j in range(NN_OUT):
        s = weights[B3_OFF + j]
        row = W3_OFF + j * NN_H2
        for i in range(NN_H2):
            s += weights[row + i] * h2[i]
        logits[j] = s
        if j == 0 or s > max_l:
            max_l = s
            best = j

    exps = [exp_approx(l - max_l) for l in logits]
    inv = 1.0 / sum(exps)
    probs = [e * inv for e in exps]
    return best, probs


def train_stdlib(train_data: List[Tuple[List[float], int]], epochs: int, lr: float, seed: int) -> List[float]:
    """Pure-Python SGD trainer with zero dependencies (uses sparse active-feature updates)."""
    rng = random.Random(seed)
    w = [0.0] * TOTAL_PARAMS
    s1 = math.sqrt(2.0 / NN_IN)
    s2 = math.sqrt(2.0 / NN_H1)
    s3 = math.sqrt(2.0 / NN_H2)
    for i in range(B1_OFF):
        w[i] = rng.gauss(0.0, s1 * 0.5)
    for i in range(W2_OFF, B2_OFF):
        w[i] = rng.gauss(0.0, s2 * 0.5)
    for i in range(W3_OFF, B3_OFF):
        w[i] = rng.gauss(0.0, s3 * 0.5)

    # Precompute active input indices (only 18 of 64 semantic inputs are non-zero in Prototype 0.1)
    active_in = sorted({i for x, _ in train_data for i, v in enumerate(x) if v != 0.0})

    for ep in range(1, epochs + 1):
        rng.shuffle(train_data)
        loss_sum = 0.0
        correct = 0
        for x, target in train_data:
            # Forward
            h1 = [0.0] * NN_H1
            for j in range(NN_H1):
                s = w[B1_OFF + j]
                row = W1_OFF + j * NN_IN
                for i in active_in:
                    s += w[row + i] * x[i]
                h1[j] = s if s > 0.0 else 0.0

            h2 = [0.0] * NN_H2
            for j in range(NN_H2):
                s = w[B2_OFF + j]
                row = W2_OFF + j * NN_H1
                for i in range(NN_H1):
                    v = h1[i]
                    if v > 0.0:
                        s += w[row + i] * v
                h2[j] = s if s > 0.0 else 0.0

            logits = [0.0] * NN_OUT
            max_l = -1e9
            pred = 0
            for j in range(NN_OUT):
                s = w[B3_OFF + j]
                row = W3_OFF + j * NN_H2
                for i in range(NN_H2):
                    v = h2[i]
                    if v > 0.0:
                        s += w[row + i] * v
                logits[j] = s
                if j == 0 or s > max_l:
                    max_l = s
                    pred = j

            exps = [math.exp(l - max_l) for l in logits]
            inv = 1.0 / sum(exps)
            probs = [e * inv for e in exps]
            loss_sum += -math.log(max(probs[target], 1e-12))
            if pred == target:
                correct += 1

            # Backward (cross-entropy + softmax)
            d_logits = probs
            d_logits[target] -= 1.0

            d_h2 = [0.0] * NN_H2
            for j in range(NN_OUT):
                dl = d_logits[j]
                if abs(dl) < 1e-9:
                    continue
                row = W3_OFF + j * NN_H2
                w[B3_OFF + j] -= lr * dl
                step = lr * dl
                for i in range(NN_H2):
                    v = h2[i]
                    if v > 0.0:
                        d_h2[i] += w[row + i] * dl
                        w[row + i] -= step * v

            d_h1 = [0.0] * NN_H1
            for j in range(NN_H2):
                if h2[j] <= 0.0:
                    continue
                dh = d_h2[j]
                if abs(dh) < 1e-9:
                    continue
                row = W2_OFF + j * NN_H1
                w[B2_OFF + j] -= lr * dh
                step = lr * dh
                for i in range(NN_H1):
                    v = h1[i]
                    if v > 0.0:
                        d_h1[i] += w[row + i] * dh
                        w[row + i] -= step * v

            for j in range(NN_H1):
                if h1[j] <= 0.0:
                    continue
                dh = d_h1[j]
                if abs(dh) < 1e-9:
                    continue
                row = W1_OFF + j * NN_IN
                w[B1_OFF + j] -= lr * dh
                step = lr * dh
                for i in active_in:
                    w[row + i] -= step * x[i]

        if ep == 1 or ep % 5 == 0 or ep == epochs:
            acc = 100.0 * correct / len(train_data)
            print(f"epoch {ep:2d}/{epochs}  loss={loss_sum / len(train_data):.4f}  train_acc={acc:.1f}%")
    return w


def train_torch(train_data: List[Tuple[List[float], int]], epochs: int, lr: float, seed: int) -> List[float]:
    import torch
    import torch.nn as nn

    torch.manual_seed(seed)
    xs = torch.tensor([x for x, _ in train_data], dtype=torch.float32)
    ys = torch.tensor([y for _, y in train_data], dtype=torch.long)

    model = nn.Sequential(
        nn.Linear(NN_IN, NN_H1),
        nn.ReLU(),
        nn.Linear(NN_H1, NN_H2),
        nn.ReLU(),
        nn.Linear(NN_H2, NN_OUT),
    )
    opt = torch.optim.Adam(model.parameters(), lr=lr)
    loss_fn = nn.CrossEntropyLoss()

    for ep in range(1, epochs + 1):
        perm = torch.randperm(len(xs))
        total_loss = 0.0
        for start in range(0, len(xs), 32):
            idx = perm[start:start + 32]
            opt.zero_grad()
            logits = model(xs[idx])
            loss = loss_fn(logits, ys[idx])
            loss.backward()
            opt.step()
            total_loss += float(loss.item()) * len(idx)
        if ep == 1 or ep % 5 == 0 or ep == epochs:
            with torch.no_grad():
                acc = float((model(xs).argmax(dim=1) == ys).float().mean().item()) * 100.0
            print(f"[torch] epoch {ep:2d}/{epochs}  loss={total_loss / len(xs):.4f}  train_acc={acc:.1f}%")

    flat: List[float] = []
    for layer in (model[0], model[2], model[4]):
        flat.extend(layer.weight.detach().cpu().view(-1).tolist())
        flat.extend(layer.bias.detach().cpu().view(-1).tolist())
    assert len(flat) == TOTAL_PARAMS, f"Expected {TOTAL_PARAMS}, got {len(flat)}"
    return flat


def validate_weights_finite(weights: Sequence[float]) -> None:
    bad = sum(1 for v in weights if not math.isfinite(v))
    if bad:
        raise ValueError(f"Model validation failed: {bad} non-finite weights detected")


def save_weights(path: str, weights: Sequence[float]) -> None:
    assert len(weights) == TOTAL_PARAMS
    validate_weights_finite(weights)
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "wb") as f:
        f.write(struct.pack(f"<{TOTAL_PARAMS}f", *weights))


def load_weights(path: str) -> List[float]:
    with open(path, "rb") as f:
        raw = f.read()
    expected = TOTAL_PARAMS * 4
    if len(raw) != expected:
        raise ValueError(f"Expected {expected} bytes, got {len(raw)}")
    weights = list(struct.unpack(f"<{TOTAL_PARAMS}f", raw))
    validate_weights_finite(weights)
    return weights


def verify_model(weights: Sequence[float], val_data: List[Tuple[List[float], int]]) -> bool:
    validate_weights_finite(weights)
    correct = 0
    per_cls_total = {c: 0 for c in ACTIVE_CLASSES}
    per_cls_ok = {c: 0 for c in ACTIVE_CLASSES}
    for x, target in val_data:
        pred, probs = infer_blood_exact(x, weights)
        assert 0.98 < sum(probs) < 1.02, f"Softmax sum out of range: {sum(probs)}"
        per_cls_total[target] += 1
        if pred == target:
            correct += 1
            per_cls_ok[target] += 1
    acc = 100.0 * correct / len(val_data)
    print(f"validation (Blood-exact exp_approx): {correct}/{len(val_data)} ({acc:.1f}%)")
    weak = [f"{ACTION_NAMES[c]}={per_cls_ok[c]}/{per_cls_total[c]}" for c in ACTIVE_CLASSES if per_cls_ok[c] < per_cls_total[c]]
    print("per-class misses:", ", ".join(weak) if weak else "none (100% on all 11 active classes)")

    # Canonical unit test scenarios from nh44-sim/neural.blood
    f_flee = [0.0] * NN_IN
    f_flee[IDX_FEAR] = 0.9
    f_flee[IDX_COURAGE] = 0.1
    f_flee[IDX_THREAT] = 0.95
    a_flee, p_flee = infer_blood_exact(f_flee, weights)

    f_obs = [0.0] * NN_IN
    f_obs[IDX_CURIOSITY] = 0.95
    f_obs[IDX_THREAT] = 0.05
    f_obs[IDX_MAGIC_ENERGY] = 0.85
    a_obs, p_obs = infer_blood_exact(f_obs, weights)

    print(f"Scenario A (high threat + fear, low courage) -> {ACTION_NAMES[a_flee]} ({p_flee[a_flee]*100:.1f}%) [expected Flee]")
    print(f"Scenario B (high curiosity + magic, low threat) -> {ACTION_NAMES[a_obs]} ({p_obs[a_obs]*100:.1f}%) [expected ObserveAnomaly]")
    return a_flee == 13 and a_obs == 18 and acc >= 95.0


def main() -> int:
    parser = argparse.ArgumentParser(description="Train/verify NH44 64-64-32-24 NPC MLP.")
    parser.add_argument("--out", default="training/nh44_mlp_weights.bin", help="Output FP32 binary path")
    parser.add_argument("--epochs", type=int, default=20)
    parser.add_argument("--per-class", type=int, default=60)
    parser.add_argument("--lr", type=float, default=None)
    parser.add_argument("--seed", type=int, default=44)
    parser.add_argument("--backend", choices=("auto", "torch", "stdlib"), default="auto")
    parser.add_argument("--verify-only", metavar="PATH", help="Verify an existing FP32 weight file")
    args = parser.parse_args()

    val_data = build_dataset(per_class=20, seed=args.seed + 999)
    if args.verify_only:
        w = load_weights(args.verify_only)
        ok = verify_model(w, val_data)
        return 0 if ok else 1

    train_data = build_dataset(per_class=args.per_class, seed=args.seed)
    use_torch = False
    if args.backend == "torch":
        use_torch = True
    elif args.backend == "auto":
        try:
            import torch  # noqa: F401
            use_torch = True
        except ImportError:
            use_torch = False

    if use_torch:
        lr = args.lr if args.lr is not None else 0.01
        weights = train_torch(train_data, args.epochs, lr, args.seed)
    else:
        lr = args.lr if args.lr is not None else 0.05
        print(f"PyTorch not installed; using pure-Python SGD backend (lr={lr}).")
        weights = train_stdlib(train_data, args.epochs, lr, args.seed)

    ok = verify_model(weights, val_data)
    save_weights(args.out, weights)
    print(f"Saved {TOTAL_PARAMS} FP32 params ({TOTAL_PARAMS * 4} bytes) -> {args.out}")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
