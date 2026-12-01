"""Read and write the dense network used by the C# campaign runner."""
import struct

import numpy as np


def read_model(path):
    with path.open("rb") as stream:
        magic, version, inputs, layers = struct.unpack("<4siii", stream.read(16))
        if magic != b"GANN" or layers != 3 or (version, inputs) not in ((1, 254), (2, 302), (3, 304)):
            raise ValueError("Unsupported Tyris neural network")
        weights, biases = [], []
        for _ in range(layers):
            width, = struct.unpack("<i", stream.read(4))
            weights.append(np.fromfile(stream, "<f4", inputs * width).reshape(width, inputs).T.copy())
            biases.append(np.fromfile(stream, "<f4", width))
            inputs = width
        classes = np.fromfile(stream, "<i4", inputs)
        if len(classes) != inputs:
            raise ValueError("Invalid action table")

        trailer = stream.read()
        metadata = trailer
        if metadata.startswith(b"GEXP"):
            _, delay, heat = struct.unpack("<4sif", metadata[:12])
            if delay <= 0 or not np.isfinite(heat) or heat <= 0:
                raise ValueError("Invalid neural sampling settings")
            metadata = metadata[12:]
        if metadata:
            if len(metadata) != 12 or metadata[:4] != b"GSPL" or version < 2:
                raise ValueError("Unknown neural metadata")
            split = struct.unpack("<ii", metadata[4:])
            if not all(0 < n < len(b) for n, b in zip(split, biases)):
                raise ValueError("Invalid neural layer split")
    return weights, biases, classes, trailer


def save_model(path, layout, layers, offsets, classes, trailer=b""):
    version, width = layout
    with path.open("wb") as stream:
        stream.write(struct.pack("<4siii", b"GANN", version, width, len(layers)))
        for weights, biases in zip(layers, offsets):
            stream.write(struct.pack("<i", len(biases)))
            stream.write(weights.T.astype("<f4").tobytes())
            stream.write(biases.astype("<f4").tobytes())
        stream.write(classes.astype("<i4").tobytes())
        stream.write(trailer)


def read_samples(path):
    with path.open("rb") as stream:
        magic, version, width = struct.unpack("<4sii", stream.read(12))
        if magic != b"GADS":
            raise ValueError(f"{path} is not a neural demonstration file")
        dtype = np.dtype([("observation", "<f4", width), ("action", "<i4")])
        if (path.stat().st_size - 12) % dtype.itemsize:
            raise ValueError(f"Incomplete sample in {path}")
        return (version, width), np.fromfile(stream, dtype=dtype)
