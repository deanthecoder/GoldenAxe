"""Fit a single stage's residual classifier and fold it into the dense ReLU network."""
from neural_model import read_model

import numpy as np


# NeuralObservation v1 starts with area (5), hero state (28), hero kind (22), then IsCamp.
CAMP = 55


def stage_rows(x, stage):
    return (x[:, (stage - 1) // 2] == 1) & (x[:, CAMP] == 0)


def forward(x, weights, biases):
    for i, (w, b) in enumerate(zip(weights, biases)):
        x = x @ w + b
        if i + 1 < len(weights):
            np.maximum(x, 0, out=x)
    return x


def fit(path, layout, x, y, epochs, stage):
    weights, biases, classes, trailer = read_model(path)
    if layout != (1, weights[0].shape[0]) or not np.isin(y, classes).all():
        raise ValueError("Demonstrations are incompatible with the parent network")

    base_logits = forward(x, weights, biases)
    labels = np.searchsorted(classes, y)
    rng = np.random.default_rng(305)
    hidden = 48
    w = rng.normal(0, 0.05, size=(x.shape[1], hidden)).astype("float32")
    b = np.zeros(hidden, dtype="float32")
    v = np.zeros((hidden, len(classes)), dtype="float32")
    params = (w, b, v)
    moment = [np.zeros_like(p) for p in params]
    variance = [np.zeros_like(p) for p in params]
    step = 0
    for epoch in range(epochs):
        order = rng.permutation(len(x))
        for start in range(0, len(x), 512):
            batch = order[start:start + 512]
            features = x[batch]
            activation = np.maximum(0, features @ w + b)
            logits = base_logits[batch] + activation @ v
            probs = np.exp(logits - logits.max(axis=1, keepdims=True))
            probs /= probs.sum(axis=1, keepdims=True)
            probs[np.arange(len(batch)), labels[batch]] -= 1
            probs /= len(batch)
            dh = (probs @ v.T) * (activation > 0)
            gradients = (features.T @ dh, dh.sum(axis=0), activation.T @ probs)
            step += 1
            for p, grad, m, var in zip(params, gradients, moment, variance):
                m *= 0.9
                m += 0.1 * grad
                var *= 0.999
                var += 0.001 * grad * grad
                p -= (0.001 * np.sqrt(1 - 0.999**step) / (1 - 0.9**step)) * m / (np.sqrt(var) + 1e-8)
        if (epoch + 1) % 8 == 0:
            print(f"Stage {stage} adapter epoch {epoch + 1}/{epochs}", flush=True)

    # Each observation is bounded by 3. The offset forces the appended ReLUs to
    # zero outside this non-camp area. Inside the selected stage the offsets cancel.
    limit = 3 * np.abs(w).sum(axis=0) + np.abs(b) + 4
    w[(stage - 1) // 2] += limit
    w[CAMP] -= limit
    b -= limit
    weights, biases = append_adapter(weights, biases, w, b, v)
    return weights, biases, classes, trailer


def append_adapter(weights, biases, w, b, v):
    hidden = len(b)
    old_in, old_out = weights[1].shape
    passthrough = np.zeros((old_in + hidden, old_out + hidden), dtype="float32")
    passthrough[:old_in, :old_out] = weights[1]
    passthrough[old_in:, old_out:] = np.eye(hidden, dtype="float32")
    weights = [np.column_stack((weights[0], w)), passthrough, np.vstack((weights[2], v))]
    biases = [np.concatenate((biases[0], b)), np.pad(biases[1], (0, hidden)), biases[2]]
    return weights, biases
