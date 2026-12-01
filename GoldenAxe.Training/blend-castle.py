"""Add learned castle button scores to the parent, optionally only before or during the boss fight."""
import argparse
import struct
import numpy as np
from pathlib import Path

from neural_model import read_model, save_model


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("parent", type=Path)
    parser.add_argument("castle", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--phase", choices=["stage", "boss", "approach"], default="stage")
    parser.add_argument("--strength", type=float, required=True)
    args = parser.parse_args()
    old, offsets, actions, settings = read_model(args.parent)
    w, b, child_actions, _ = read_model(args.castle)
    first, second = old[1].shape
    if (not np.array_equal(actions, child_actions) or w[0].shape[0] != 302 or
            not np.array_equal(w[0][:254, :first], old[0]) or not np.array_equal(w[1][:first, :second], old[1]) or
            not np.array_equal(w[2][:second], old[2]) or not np.array_equal(offsets[2], b[2]) or
            not np.array_equal(b[0][:first], offsets[0]) or not np.array_equal(b[1][:second], offsets[1]) or
            not np.all(w[1][first, :second] < 0)):
        parser.error("Castle head and parent must share the same original weights")

    boss = 254 + 12  # First feature of the dedicated Death Adder observation.
    gate = np.zeros(302, dtype="float32")
    if args.phase != "boss":
        gate[4] = 1
    if args.phase != "stage":
        gate[boss] = 1 if args.phase == "boss" else -1
    w[0][:, first] = gate
    if args.phase != "stage":
        # The first-layer castle activations already vanish in earlier stages.
        # Subtract a bound only when in the castle but outside the selected phase.
        features = w[0][:, first + 16:]
        bound = 4 + np.abs(b[0][first + 16:] + features[4]) + 3 * np.abs(features[5:]).sum(axis=0)
        features[4] -= bound
        features += gate[:, None] * bound
    w[1][first, :second] = 0  # Keep the parent's votes active.
    w[2][second] += offsets[2]  # Undo the output-bias cancellation in the standalone castle fit.
    w[2][second:] *= args.strength
    save_model(args.output, (2, 302), w, b, actions, settings + struct.pack("<4sii", b"GSPL", first, second))


if __name__ == "__main__":
    main()
