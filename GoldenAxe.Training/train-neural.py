"""Imitate the route controller with a CPU-trained ReLU network."""
import argparse
import hashlib
from pathlib import Path

import numpy as np
from sklearn.neural_network import MLPClassifier
from threadpoolctl import threadpool_limits
import stage_adapter
from neural_model import read_samples, save_model


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("model", type=Path)
    parser.add_argument("samples", type=Path, nargs="+")
    parser.add_argument("--validation", type=Path, required=True)
    parser.add_argument("--epochs", type=int, default=24)
    parent_group = parser.add_mutually_exclusive_group()
    stages = (1, 3, 5, 7, 9)
    for stage in stages:
        parent_group.add_argument(f"--stage{stage}-parent", type=Path)
    args = parser.parse_args()
    stage, parent = None, None
    for number in stages:
        path = getattr(args, f"stage{number}_parent")
        if path:
            stage, parent = number, path
            break
    layout, validation = read_samples(args.validation)
    batches = []
    for path in args.samples:
        batch_layout, records = read_samples(path)
        if layout != batch_layout:
            raise ValueError(f"Incompatible feature layout in {path}")
        batches.append(records[stage_adapter.stage_rows(records["observation"], stage)] if parent else records)
    rows = np.concatenate(batches)
    x = np.ascontiguousarray(rows["observation"])
    y = rows["action"].copy()
    del rows, records, batches
    classes = np.unique(y)
    if parent:
        print(f"Fitting Stage {stage} residual on {len(y):,} labeled ticks", flush=True)
        with threadpool_limits(limits=2):
            layers, offsets, classes, trailer = stage_adapter.fit(parent, layout, x, y, args.epochs, stage)
            logits = stage_adapter.forward(validation["observation"], layers, offsets)
            predicted = classes[logits.argmax(axis=1)]
        save_model(args.model, layout, layers, offsets, classes, trailer)
        print("Validation action SHA-256:", hashlib.sha256(predicted.astype("<i4").tobytes()).hexdigest())
        return
    model = MLPClassifier(hidden_layer_sizes=(96, 64), batch_size=512, learning_rate_init=0.001,
                          random_state=np.random.RandomState(42))
    print(f"{len(y):,} examples, {layout[1]} inputs, {len(classes)} button combinations", flush=True)
    with threadpool_limits(limits=2):
        for epoch in range(1, args.epochs + 1):
            model.partial_fit(x, y, classes=classes)
            if epoch % 4 == 0 or epoch == args.epochs:
                predicted = model.predict(validation["observation"])
                accuracy = np.mean(predicted == validation["action"])
                print(f"Epoch {epoch:2d}: held-out teacher action agreement {accuracy:.2%}", flush=True)
    save_model(args.model, layout, model.coefs_, model.intercepts_, model.classes_)
    print("Validation action SHA-256:", hashlib.sha256(predicted.astype("<i4").tobytes()).hexdigest())


if __name__ == "__main__":
    main()
