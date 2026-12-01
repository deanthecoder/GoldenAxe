"""Fold independently trained stage corrections sharing one parent into a single network."""
import argparse
from pathlib import Path

import numpy as np

from neural_model import read_model, save_model
from stage_adapter import CAMP, append_adapter


def inactive_outside_stage(w, b, stage):
    # Area is one-hot, camp is binary, and every other observation is bounded by 3.
    bound = 3 * (np.abs(w[5:CAMP]).sum(axis=0) + np.abs(w[CAMP + 1:]).sum(axis=0))
    for area in range(5):
        for camp in (0, 1):
            if area != (stage - 1) // 2 or camp:
                if np.any(bound + b + w[area] + camp * w[CAMP] >= 0):
                    return False
    return True


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("parent", type=Path)
    parser.add_argument("output", type=Path)
    stages = (1, 3, 5, 7, 9)
    for stage in stages:
        parser.add_argument(f"--stage{stage}", type=Path)
    args = parser.parse_args()
    base, offsets, classes, trailer = read_model(args.parent)
    if base[0].shape[0] != 254:
        parser.error("This exporter combines v1 stage corrections")
    weights, biases = base, offsets
    for stage in stages:
        path = getattr(args, f"stage{stage}")
        if path is None:
            continue
        child, child_bias, actions, child_trailer = read_model(path)
        w = child[0][:, len(offsets[0]):]
        b = child_bias[0][len(offsets[0]):]
        v = child[2][len(offsets[1]):]
        if (not len(b) or child_trailer != trailer or not np.array_equal(actions, classes)
                or not inactive_outside_stage(w, b, stage)):
            parser.error(f"{path} does not contain a compatible Stage {stage} correction")
        restored, restored_bias = append_adapter(base, offsets, w, b, v)
        if not all(np.array_equal(x, y) for x, y in zip(restored + restored_bias, child + child_bias)):
            parser.error(f"{path} changed weights outside its correction or used a different parent")
        weights, biases = append_adapter(weights, biases, w, b, v)
    if weights is base:
        parser.error("Supply at least one stage correction")
    save_model(args.output, (1, base[0].shape[0]), weights, biases, classes, trailer)


if __name__ == "__main__":
    main()
