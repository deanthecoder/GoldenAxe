"""Distil castle combat into two hidden layers of a single campaign network."""
import argparse
import struct
from pathlib import Path

import numpy as np
from sklearn.neural_network import MLPClassifier
from threadpoolctl import threadpool_limits

from neural_model import read_model, save_model, read_samples


def export(path, parent, model, mean, std, classes):
    old, bias, actions, settings = parent
    if old[0].shape[0] != 254:
        raise ValueError("Use the campaign checkpoint before castle training as the parent")

    # Embed normalized features and sklearn's classifier in the existing dense graph.
    width = 302
    first = np.ascontiguousarray(model.coefs_[0] / std[:, None])
    first_bias = model.intercepts_[0] - mean @ first
    last = np.zeros((model.coefs_[2].shape[0], len(actions)), dtype="float32")
    last_bias = np.full(len(actions), -64, dtype="float32")
    action_columns = np.searchsorted(actions, classes)
    last[:, action_columns] = model.coefs_[2]
    last_bias[action_columns] = model.intercepts_[2]

    old_first, old_second = old[1].shape
    hidden, second = model.coefs_[1].shape
    # One relay carries the castle's one-hot area input into each following layer.
    # Pad the block to a SIMD boundary, leaving the last 48 units available to reward training.
    padded = 16
    w1 = np.zeros((width, old_first + padded + hidden), dtype="float32")
    w1[:254, :old_first] = old[0]
    w1[4, old_first] = 1
    limit = 3 * np.abs(first).sum(axis=0) + np.abs(first_bias) + 4
    w1[:, -hidden:] = first
    w1[4, -hidden:] += limit
    b1 = np.concatenate([bias[0], np.zeros(padded, dtype="float32"), first_bias - limit])

    w2 = np.zeros((w1.shape[1], old_second + padded + second), dtype="float32")
    w2[:old_first, :old_second] = old[1]
    # This upper bound silences the earlier policy's second-layer units in the castle.
    bound = np.maximum(0, 3 * np.abs(old[0]).sum(axis=0) + bias[0])
    w2[old_first, :old_second] = -(bound @ np.maximum(0, old[1]) + np.abs(bias[1]) + 4)
    w2[old_first, old_second] = 1
    w2[old_first, -second:] = model.intercepts_[1]
    w2[-hidden:, -second:] = model.coefs_[1]
    b2 = np.pad(bias[1], (0, padded + second))

    w3 = np.zeros((w2.shape[1], len(actions)), dtype="float32")
    w3[:old_second] = old[2]
    w3[old_second] = last_bias - bias[2]
    w3[-second:] = last
    save_model(path, (2, width), [w1, w2, w3], [b1, b2, bias[2]], actions,
               settings + struct.pack("<4sii", b"GSPL", old_first, old_second))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("parent", type=Path)
    parser.add_argument("output", type=Path, help="Use {epoch} in the filename to save intermediate fits")
    parser.add_argument("samples", type=Path, nargs="+")
    parser.add_argument("--epochs", type=int, default=32)
    args = parser.parse_args()
    parent = read_model(args.parent)
    batches = []
    for path in args.samples:
        layout, batch = read_samples(path)
        if layout != (2, 302) or not np.all(batch["observation"][:, 4] == 1):
            raise ValueError(f"Expected castle observations in {path}")
        batches.append(batch)
    rows = np.concatenate(batches)
    del batches, batch
    x, y = rows["observation"], rows["action"]
    # Responsive states get full representation. Retain a sample of the other frames.
    keep = (x[:, 294] == 1) | (x[:, 5 + 18] == 1) | (np.arange(len(x)) % 4 == 0)
    x = np.ascontiguousarray(x[keep])
    y = y[keep]
    del rows
    classes = np.unique(y)
    if not np.isin(classes, parent[2]).all():
        raise ValueError("Teacher used a button combination absent from the parent")
    mean = x.mean(axis=0)
    std = np.maximum(x.std(axis=0), 0.15)
    x -= mean
    x /= std
    model = MLPClassifier(hidden_layer_sizes=(128, 48), batch_size=512,
                          learning_rate_init=0.001, random_state=np.random.RandomState(934))
    print(f"Training on {len(y):,} castle decisions with {x.shape[1]} inputs", flush=True)
    with threadpool_limits(limits=2):
        for epoch in range(1, args.epochs + 1):
            model.partial_fit(x, y, classes=classes)
            if epoch == args.epochs or ("{epoch}" in str(args.output) and epoch % 8 == 0):
                export(Path(str(args.output).replace("{epoch}", str(epoch))), parent, model, mean, std, classes)
                print(f"Saved epoch {epoch}", flush=True)


if __name__ == "__main__":
    main()
