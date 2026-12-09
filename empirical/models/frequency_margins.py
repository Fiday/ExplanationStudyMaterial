#!/usr/bin/env python3
"""Reproducible ordinal mixed-model analysis for the CarSplaining study.

Fits cumulative-logit models with a participant random intercept by maximum
likelihood. The participant-level likelihood is integrated with Gauss--Hermite
quadrature. No specialist mixed-model package is required.
"""

from __future__ import annotations

import argparse
from dataclasses import dataclass
from pathlib import Path

import numpy as np
import pandas as pd
from scipy.optimize import minimize
from scipy.special import expit, logsumexp


PREDICTORS = [
    "session_2",
    "session_3",
    "high_criticality",
    "high_traffic",
    "highway",
    "session_2_x_high_criticality",
    "session_3_x_high_criticality",
]


@dataclass
class Fit:
    outcome: str
    names: list[str]
    params: np.ndarray
    covariance: np.ndarray
    log_likelihood: float
    converged: bool
    message: str
    n_obs: int
    n_groups: int
    quadrature_points: int


def design_matrix(df: pd.DataFrame) -> np.ndarray:
    session_2 = (df["sessionIndex"] == 2).astype(float)
    session_3 = (df["sessionIndex"] == 3).astype(float)
    critical = df["scenarioSetting_eventCriticality"].astype(float)
    return np.column_stack(
        [
            session_2,
            session_3,
            critical,
            df["scenarioSetting_trafficDensity"].astype(float),
            df["scenarioSetting_roadType"].astype(float),
            session_2 * critical,
            session_3 * critical,
        ]
    )


def unpack(parameters: np.ndarray, n_beta: int) -> tuple[np.ndarray, np.ndarray, float]:
    beta = parameters[:n_beta]
    cut_1 = parameters[n_beta]
    cut_2 = cut_1 + np.exp(parameters[n_beta + 1])
    sigma = np.exp(parameters[n_beta + 2])
    return beta, np.array([cut_1, cut_2]), sigma


def category_probability(y: np.ndarray, eta: np.ndarray, cuts: np.ndarray) -> np.ndarray:
    lower = np.where(y == 0, 0.0, expit(cuts[np.maximum(y - 1, 0)] - eta))
    upper = np.where(y == 2, 1.0, expit(cuts[np.minimum(y, 1)] - eta))
    return np.clip(upper - lower, 1e-12, 1.0)


def negative_log_likelihood(
    parameters: np.ndarray,
    x: np.ndarray,
    y: np.ndarray,
    groups: np.ndarray,
    nodes: np.ndarray,
    weights: np.ndarray,
) -> float:
    beta, cuts, sigma = unpack(parameters, x.shape[1])
    linear = x @ beta
    total = 0.0
    log_weights = np.log(weights) - 0.5 * np.log(np.pi)
    for group in np.unique(groups):
        idx = groups == group
        random_intercepts = np.sqrt(2.0) * sigma * nodes
        group_log_likelihood = []
        for random_intercept in random_intercepts:
            probability = category_probability(
                y[idx], linear[idx] + random_intercept, cuts
            )
            group_log_likelihood.append(np.log(probability).sum())
        total += logsumexp(log_weights + np.asarray(group_log_likelihood))
    return -float(total)


def numerical_hessian(function, parameters: np.ndarray) -> np.ndarray:
    """Central-difference Hessian with scale-aware step sizes."""
    p = len(parameters)
    steps = 1e-4 * np.maximum(1.0, np.abs(parameters))
    hessian = np.zeros((p, p))
    f0 = function(parameters)
    for i in range(p):
        ei = np.zeros(p)
        ei[i] = steps[i]
        hessian[i, i] = (
            function(parameters + ei) - 2.0 * f0 + function(parameters - ei)
        ) / steps[i] ** 2
        for j in range(i + 1, p):
            ej = np.zeros(p)
            ej[j] = steps[j]
            value = (
                function(parameters + ei + ej)
                - function(parameters + ei - ej)
                - function(parameters - ei + ej)
                + function(parameters - ei - ej)
            ) / (4.0 * steps[i] * steps[j])
            hessian[i, j] = value
            hessian[j, i] = value
    return hessian


def fit_model(
    df: pd.DataFrame,
    outcome: str,
    quadrature_points: int = 30,
    included_predictors: list[int] | None = None,
) -> Fit:
    model_df = df.dropna(subset=[outcome]).copy()
    x_full = design_matrix(model_df)
    included_predictors = (
        list(range(x_full.shape[1]))
        if included_predictors is None
        else included_predictors
    )
    x = x_full[:, included_predictors]
    names = [PREDICTORS[i] for i in included_predictors]
    y = model_df[outcome].astype(int).to_numpy() - 1
    groups = model_df["participantId"].astype(str).to_numpy()
    nodes, weights = np.polynomial.hermite.hermgauss(quadrature_points)

    counts = np.bincount(y, minlength=3) / len(y)
    cumulative = np.clip(np.cumsum(counts)[:2], 0.01, 0.99)
    initial_cuts = np.log(cumulative / (1.0 - cumulative))
    initial = np.r_[
        np.zeros(x.shape[1]),
        initial_cuts[0],
        np.log(max(initial_cuts[1] - initial_cuts[0], 0.2)),
        np.log(0.5),
    ]

    objective = lambda par: negative_log_likelihood(
        par, x, y, groups, nodes, weights
    )
    result = minimize(
        objective,
        initial,
        method="BFGS",
        options={"gtol": 1e-7, "maxiter": 3000},
    )
    if not result.success:
        derivative_free = minimize(
            objective,
            result.x,
            method="Powell",
            options={"xtol": 1e-8, "ftol": 1e-10, "maxiter": 5000},
        )
        result = minimize(
            objective,
            derivative_free.x,
            method="BFGS",
            options={"gtol": 1e-5, "maxiter": 3000},
        )
        if not result.success and derivative_free.fun <= result.fun + 1e-7:
            result = derivative_free

    hessian = numerical_hessian(objective, result.x)
    covariance = np.linalg.pinv(hessian)
    return Fit(
        outcome=outcome,
        names=names + ["cut_1", "log_cut_distance", "log_random_intercept_sd"],
        params=result.x,
        covariance=covariance,
        log_likelihood=-float(result.fun),
        converged=bool(result.success),
        message=str(result.message),
        n_obs=len(model_df),
        n_groups=model_df["participantId"].nunique(),
        quadrature_points=quadrature_points,
    )


def average_probabilities(
    fit: Fit, df: pd.DataFrame, set_values: dict[str, int], points: int = 30
) -> np.ndarray:
    model_df = df.dropna(subset=[fit.outcome]).copy()
    for column, value in set_values.items():
        model_df[column] = value
    x = design_matrix(model_df)
    beta, cuts, sigma = unpack(fit.params, len(PREDICTORS))
    nodes, weights = np.polynomial.hermite.hermgauss(points)
    random_intercepts = np.sqrt(2.0) * sigma * nodes
    normalized_weights = weights / np.sqrt(np.pi)
    result = np.zeros(3)
    for random_intercept, weight in zip(random_intercepts, normalized_weights):
        eta = x @ beta + random_intercept
        cumulative_1 = expit(cuts[0] - eta)
        cumulative_2 = expit(cuts[1] - eta)
        probabilities = np.column_stack(
            [cumulative_1, cumulative_2 - cumulative_1, 1.0 - cumulative_2]
        )
        result += weight * probabilities.mean(axis=0)
    return result


def main():
    parser = argparse.ArgumentParser(description="Model-standardized category probabilities for the frequency outcome.")
    parser.add_argument("--data", type=Path, required=True)
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()
    df = pd.read_csv(args.data)
    df = df.loc[df["ExplanationGiven"].eq(1)].copy()
    full = fit_model(df, "frequencyOfUse")
    if not full.converged:
        raise RuntimeError(full.message)
    rows = []
    for variable, column, levels in [
        ("session", "sessionIndex", (1, 2, 3)),
        ("criticality", "scenarioSetting_eventCriticality", (0, 1)),
        ("traffic", "scenarioSetting_trafficDensity", (0, 1)),
        ("road_type", "scenarioSetting_roadType", (0, 1)),
    ]:
        for value in levels:
            probs = average_probabilities(full, df, {column: value})
            rows.append(dict(variable=variable, level=value, Keep=probs[0], Less=probs[1], Never=probs[2]))
    args.output_dir.mkdir(exist_ok=True, parents=True)
    pd.DataFrame(rows).to_csv(args.output_dir / "frequency_probabilities.csv", index=False)


if __name__ == "__main__":
    main()
