"""Tune Tyris's magic button score for finishing Death Adder and conserving large potion stocks."""
import argparse
import struct
from pathlib import Path

import numpy as np

from neural_model import read_model, save_model


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("parent", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--boss-health", type=int, default=6, help="HP below which the bonus starts")
    parser.add_argument("--strength", type=float, default=2048, help="Maximum scale of the finishing preference")
    parser.add_argument("--conserve", type=float, default=0,
                        help="Lower the magic button score for a large stock facing a small, ordinary group")
    args = parser.parse_args()
    weights, biases, actions, metadata = read_model(args.parent)
    if metadata[-12:-8] != b"GSPL" or weights[0].shape[0] != 302:
        parser.error("Expected the castle-trained network")
    first, second = struct.unpack("<ii", metadata[-8:])
    inputs, hidden, outputs = weights
    # Use spare units reserved by the castle exporter. Other actions keep their original scores.
    empty, ready, finish = range(first + 1, first + 4)
    cast = second + 1
    spare = slice(empty, finish + 1)
    if any(np.any(block) for block in (inputs[:, spare], biases[0][spare], hidden[spare],
                                       hidden[:, cast], biases[1][cast], outputs[cast])):
        parser.error("Expected spare castle units")
    if not 0 < args.boss_health <= 64 or not np.isfinite(args.strength) or args.strength < 0:
        parser.error("Expected a health threshold of 1 to 64 and a finite nonnegative strength")

    # ReLU yields 1 for empty stock in the castle and 0 when at least one bottle is held.
    # The stage weight keeps this unit silent elsewhere, including under the loader's bounds check.
    inputs[4, empty], inputs[67, empty], biases[0][empty] = 32, -8, -31
    inputs[294, ready] = 1  # Tyris is free to act.
    inputs[277, finish] = args.boss_health / 64  # Death Adder can be hit by magic.
    inputs[275, finish] = -1  # Remaining boss health as a fraction of 64.

    # The finishing signal lies in [0, 1]. Either blocker cancels the entire bonus.
    hidden[empty, cast], hidden[ready, cast], hidden[finish, cast] = -16, 16, 1
    biases[1][cast] = -16
    outputs[cast, (actions & 64) != 0] = args.strength
    layout = (2, 302)
    if args.conserve:
        if not np.isfinite(args.conserve) or args.conserve < 0:
            parser.error("Expected a finite nonnegative conservation preference")
        units = slice(first + 4, first + 8)
        save = second + 2
        if any(np.any(block) for block in (inputs[:, units], biases[0][units], hidden[units],
                                           hidden[:, save], biases[1][save], outputs[save])):
            parser.error("Expected spare units for the conservation preference")
        layout = (3, 304)
        inputs = weights[0] = np.pad(inputs, ((0, 2), (0, 0)))
        small_stock, crowd, low_health, threat = range(units.start, units.stop)
        # Each ReLU cancels the penalty when its condition holds.
        inputs[67, small_stock], biases[0][small_stock] = -8, 5   # Four bottles or fewer
        inputs[219, crowd], biases[0][crowd] = 4, -2              # Three targets or more
        inputs[66, low_health], biases[0][low_health] = -64, 33  # Half health or less
        inputs[[302, 303, 55], threat] = 1  # Heavy target, immediate threat or camp
        hidden[units, save], biases[1][save] = -1, 1
        outputs[save, (actions & 64) != 0] = -args.conserve
    save_model(args.output, layout, weights, biases, actions, metadata)


if __name__ == "__main__":
    main()
