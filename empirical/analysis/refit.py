"""Reproduce the corrected manuscript ordinal analyses from the empirical exports.

The accompanying ordinal_models.py is the model library used in the reviewer analyses.
Pass --inputs PATH and --output PATH and select primary, crossed or omissions.
"""
import argparse
from pathlib import Path
import json

import numpy as np
import pandas as pd
from scipy.special import expit, logsumexp
from scipy.optimize import minimize
from scipy.stats import chi2
from numpy.polynomial.hermite import hermgauss
from ordinal_models import OrdinalModel, design, lrt, log_probs_derivatives


KEY = ["participant", "session", "criticality", "traffic", "highway"]
RENAME = dict(participantId="participant", sessionIndex="session",
              scenarioSetting_eventCriticality="criticality",
              scenarioSetting_trafficDensity="traffic", scenarioSetting_roadType="highway")
LABELS = {"frequencyOfUse": ["Keep", "Less", "Never"],
          "levelOfDetail": ["Less", "Keep", "More"],
          "levelOfEmpathy": ["Less", "Keep", "More"]}


def load_trials(inputs):
    ratings = pd.read_csv(inputs / "UserDataCombined.csv").rename(columns=RENAME)
    generated = pd.read_csv(inputs / "CombinedExplanations.csv").rename(columns=RENAME)
    rows = ratings.merge(generated[KEY + ["incidentId", "type"]], on=KEY,
                         how="outer", validate="one_to_one", indicator=True)
    if not rows["_merge"].eq("both").all() or not rows.ExplanationGiven.eq(rows.type.astype(int)).all():
        raise ValueError("The study exports do not agree on the incident opportunities.")
    rows["incident"] = rows.session.astype(str) + "_" + rows.incidentId.astype(str)
    shown = rows.ExplanationGiven.eq(1)
    for outcome, labels in LABELS.items():
        if not rows.loc[shown, outcome].isin([1, 2, 3]).all() or rows.loc[~shown, outcome].notna().any():
            raise ValueError("Invalid response codes or structural missingness: " + outcome)
        rows[outcome + "_label"] = rows[outcome].map(dict(enumerate(labels, 1)))
    rows["frequency"] = rows.frequencyOfUse_label
    history = pd.read_csv(inputs / "feedback_transition_rows.csv").rename(columns={
        "participantId": "participant", "fromSession": "session", "eventCriticality": "criticality",
        "trafficDensity": "traffic", "roadType": "highway", "previousIncidentId": "incidentId"})
    history = history[history.reviewMatchStatus.eq("clean_exact_match")].merge(
        rows[KEY + ["incidentId"] + [name+"_label" for name in LABELS]], on=KEY + ["incidentId"],
        how="left", validate="one_to_one")
    for name in LABELS:
        if not history[name].str.split().str[0].str.title().eq(history[name + "_label"]).all():
            raise ValueError("Recorded feedback history contradicts mapping for " + name)
    print(f"{len(rows)} opportunities, {shown.sum()} rated, {len(history)} matched feedback records.",
          flush=True)
    return rows.sort_values(KEY)


def quadrature_start(model, initial):
    """Search threshold locations and SDs when fixed quadrature induces local maxima."""
    y = model.y[:, None]
    nodes = model.nodes
    _, groups = np.unique(model.group_codes[0], return_inverse=True)
    membership = np.eye(groups.max()+1)[groups].T
    def objective(t):
        gap = np.exp(t[1])
        eta = (model.X @ t[2:-1])[:,None] + t[-1]*nodes[None,:]
        lp,g,_ = log_probs_derivatives(eta,t[0],gap,y)
        node_ll = membership @ lp + model.logweights
        group_ll = logsumexp(node_ll, axis=1)
        weights = np.exp(node_ll - group_ll[:,None])[groups]
        dg = np.where(y==0, 0, np.where(y==2, -expit(t[0]+gap-eta),
                      expit(eta-t[0]-gap) + 1/np.expm1(gap)))
        wg = weights*g
        grad = np.r_[-wg.sum(), gap*(weights*dg).sum(),
                     model.X.T @ wg.sum(axis=1), wg.sum(axis=0) @ nodes]
        return -group_ll.sum(), -grad
    bounds = [(-25,25),(-8,6)] + [(-25,25)]*model.p + [(0,20)]
    best = None
    for scale in (.75,1,1.3):
        for offset in (-1, -.5, 0, .5, 1):
            start = np.array(initial, copy=True)
            start[0] += offset*initial[-1]*np.pi/np.sqrt(model.nq)
            start[-1] *= scale
            opt = minimize(objective,start,jac=True,bounds=bounds,method="L-BFGS-B",
                           options={"gtol":1e-8,"ftol":1e-14,"maxiter":1000})
            if best is None or opt.fun<best.fun:
                best=opt
    if not np.isclose(best.fun,model.objective(best.x),rtol=0,atol=1e-8):
        raise ArithmeticError("Vectorized likelihood differed from model library")
    return best.x


def fit(rows, outcome, method, selection=None, association=False, quadrature=30):
    x, terms = design(rows, interaction=not association, association=association)
    if selection is not None:
        x, terms = x[:, selection], [terms[index] for index in selection]
    groups = {"participant": rows.participant}
    if method == "laplace":
        groups["incident"] = rows.incident
    initial = None
    if method == "gh":
        # A participant-only Laplace fit supplies an additional starting point
        # for the nonadaptive quadrature likelihood, which can have local modes.
        starting_model = OrdinalModel(rows[outcome], x, terms, groups, method="laplace")
        initial = starting_model.fit(multistart=False, compute_hessian=False)["theta"]
    model = OrdinalModel(rows[outcome], x, terms, groups, method=method, nq=quadrature)
    if method == "gh" and outcome == "levelOfEmpathy":
        initial = quadrature_start(model, initial)
    result = model.fit(initial=initial)
    if not result["optimizer_success"] or result["hessian_min_eigenvalue"] <= 0:
        raise ArithmeticError("Unconverged model: " + str(result))
    return result


def tables(fits, tests, out, stem):
    pd.DataFrame([{"model": name, **r} for name, result in fits.items()
                  for r in result["terms"]]).to_csv(out / (stem + "_coefficients.csv"), index=False)
    pd.DataFrame(tests).to_csv(out / (stem + "_tests.csv"), index=False)
    pd.DataFrame([{"model": name, **{k: r[k] for k in ("method", "quadrature_points", "n", "loglik",
                      "optimizer_success", "hessian_min_eigenvalue", "max_abs_active_gradient")}}
                  for name, r in fits.items()]).to_csv(out / (stem + "_diagnostics.csv"), index=False)


def primary(rows, out):
    fits, tests, sensitivity = {}, [], []
    for name in LABELS:
        full = fit(rows, name, "gh")
        fits[name] = full
        for comparison, columns, df in [("session", [2,3,4], 4), ("interaction", list(range(5)), 2)]:
            reduced = fit(rows, name, "gh", columns)
            if reduced["loglik"] > full["loglik"] + 1e-6:
                raise ArithmeticError("Nested participant fit exceeded full likelihood for " + name)
            fits[name+"_"+comparison+"_null"] = reduced
            tests.append({"outcome": name, "comparison": comparison, **lrt(full, reduced, df)})
        later = fit(rows[rows.session > 1], name, "gh", [1,2,3,4,6])
        fits[name+"_later"] = later
        x = np.array([a["beta"] for a in full["terms"]])
        for q in (20, 40):
            alternative = fit(rows, name, "gh", quadrature=q)
            fits[f"{name}_q{q}"] = alternative
            xq = np.array([a["beta"] for a in alternative["terms"]])
            sensitivity.append(dict(outcome=name, quadrature_points=q,
                                    max_abs_fixed_effect_difference=float(np.max(abs(x-xq)))))
        print("Primary models complete for "+name, flush=True)
    tables(fits, tests, out, "participant")
    pd.DataFrame(sensitivity).to_csv(out/"participant_quadrature_sensitivity.csv", index=False)


def crossed(rows, out):
    fits, tests = {}, []
    for name in LABELS:
        full = fit(rows, name, "laplace")
        reduced = fit(rows, name, "laplace", [2,3,4])
        fits[name] = full
        fits[name+"_session_null"] = reduced
        tests.append({"outcome": name, "comparison":"session", **lrt(full, reduced, 4)})
    assoc = fit(rows, "levelOfDetail", "laplace", association=True)
    reduced = fit(rows, "levelOfDetail", "laplace", list(range(5)), association=True)
    fits.update(detail_by_frequency=assoc, detail_by_frequency_null=reduced)
    tests.append({"outcome":"levelOfDetail", "comparison":"frequency", **lrt(assoc, reduced, 2)})
    tables(fits, tests, out, "crossed")


def marginal_keep(rows, fits, level):
    """Population-averaged Keep prediction standardized over rated rows."""
    x,_ = design(rows.assign(criticality=level))
    theta = fits["theta"]
    eta = x @ np.array(theta[2:2+x.shape[1]])
    sd = np.sqrt(sum(s**2 for s in fits["sd"].values()))
    nodes, weights = hermgauss(40)
    return float((expit(theta[0] - eta[:,None] - (np.sqrt(2)*sd*nodes)[None,:])
                  @ (weights / np.sqrt(np.pi))).mean())


def omissions(rows, out):
    records=[]
    for incident in [None, *sorted(rows.incident.unique())]:
        data = rows if incident is None else rows[rows.incident.ne(incident)]
        result = fit(data, "frequencyOfUse", "laplace")
        odds_ratio = next(r["odds_ratio"] for r in result["terms"] if r["term"] == "highway")
        # Standardize every refit to the same empirical covariate distribution
        # for a common target population. Also report the retained-row contrast.
        low, high = [marginal_keep(rows, result, c) for c in (0,1)]
        kept_low, kept_high = [marginal_keep(data, result, c) for c in (0,1)]
        records.append(dict(omitted=incident or "none", n=len(data), highway_odds_ratio=odds_ratio,
                            low_keep=low, high_keep=high, criticality_change_pp=100*(high-low),
                            retained_row_change_pp=100*(kept_high-kept_low),
                            hessian_min_eigenvalue=result["hessian_min_eigenvalue"],
                            max_abs_active_gradient=result["max_abs_active_gradient"]))
        pd.DataFrame(records).to_csv(out/"incident_omissions.csv", index=False)
        print("Completed omission "+str(incident),flush=True)


def trust(rows, out):
    values = rows.groupby(["participant","session"]).STS_mean
    if not values.nunique().eq(1).all():
        raise ValueError("Variable trust score within participant and session")
    y = values.first().unstack().to_numpy()
    n,t = y.shape
    means = y.mean(axis=0)
    residuals = y - means[None,:] - y.mean(axis=1)[:,None] + y.mean()
    residual_variance = np.sum(residuals**2)/(n*(t-1))
    random_variance = np.var(y.mean(axis=1)) - residual_variance/t
    if random_variance <= 0:
        raise ArithmeticError("Balanced random-intercept ML solution on boundary")
    contrasts = means[1:] - means[0]
    covariance = residual_variance/n * (np.ones((t-1,t-1)) + np.eye(t-1))
    wald = contrasts @ np.linalg.solve(covariance, contrasts)
    payload = dict(n_participants=n, n_observations=n*t, session_means=means.tolist(),
                   session_sds=y.std(axis=0, ddof=1).tolist(), wald_chi2=float(wald), df=t-1,
                   p=float(chi2.sf(wald,t-1)))
    (out/"trust.json").write_text(json.dumps(payload, indent=2)+"\n",encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--inputs", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--run", required=True, choices=["primary","crossed","omissions","trust"])
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    trials = load_trials(args.inputs)
    if args.run == "trust":
        trust(trials, args.output)
    else:
        {"primary": primary, "crossed": crossed, "omissions": omissions}[args.run](
            trials.loc[trials.ExplanationGiven.eq(1)], args.output)
