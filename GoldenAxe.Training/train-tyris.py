"""Fit a Tyris decision tree to demonstrations recorded by GoldenAxe.Training."""
import argparse
import json
import struct
from pathlib import Path

import numpy as np
from sklearn.tree import DecisionTreeClassifier


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("demonstrations", type=Path)
    parser.add_argument("model", type=Path)
    parser.add_argument("--recoveries", type=Path, nargs="+", default=[])
    args = parser.parse_args()
    batches = []
    layout = None
    for path in [args.demonstrations, *args.recoveries]:
        with path.open("rb") as stream:
            version, features = struct.unpack("<ii", stream.read(8))
            if layout and layout != (version, features):
                raise ValueError(f"Incompatible observation layout in {path}")
            layout = version, features
            batches.append(np.fromfile(stream, dtype=[("obs", "<f4", (features,)), ("action", "<i4")]))
    records = np.concatenate(batches)

    classifier = DecisionTreeClassifier(max_depth=24, min_samples_leaf=3, random_state=42)
    classifier.fit(records["obs"], records["action"])
    tree = classifier.tree_
    model = {
        "version": version, "features": features,
        "feature": tree.feature.tolist(), "threshold": tree.threshold.tolist(),
        "left": tree.children_left.tolist(), "right": tree.children_right.tolist(),
        "action": classifier.classes_[tree.value[:, 0, :].argmax(axis=1)].tolist(),
    }
    args.model.write_text(json.dumps(model, separators=(",", ":")) + "\n", encoding="utf-8")
    print(f"{len(records):,} examples, {tree.n_leaves:,} leaves, {classifier.n_classes_} distinct inputs")


if __name__ == "__main__":
    main()
