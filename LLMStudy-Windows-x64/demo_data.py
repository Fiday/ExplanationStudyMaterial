"""Create fictional review fixtures without reading any study records."""
import csv
import itertools
import tempfile
from pathlib import Path


def ensure_demo(directory):
    directory = Path(directory)
    names = ("UserDataCombined.csv", "CombinedExplanations.csv", "feedback_transition_rows.csv")
    if directory.exists():
        if all((directory / name).is_file() for name in names):
            return directory
        raise FileExistsError(f"Incomplete demo directory: {directory}. Choose an empty location.")

    ratings, explanations, transitions = [], [], []
    for person in range(1, 5):
        previous = {}
        for session in (1, 2, 3):
            for incident, context in enumerate(itertools.product(range(2), repeat=3), start=1):
                criticality, traffic, road = context
                pid = f"DEMO_{person:02d}"
                shown = session == 1 or (person + session + incident) % 5 != 0
                detail = 1 + (person + session + incident) % 3
                empathy = 1 + (2 * person + incident) % 3
                frequency = 1 + (person + 2 * session + incident) % 3
                common = dict(participantId=pid, sessionIndex=session,
                              scenarioSetting_eventCriticality=criticality,
                              scenarioSetting_trafficDensity=traffic, scenarioSetting_roadType=road)
                ratings.append(dict(**common, trialId=incident, ExplanationGiven=int(shown),
                                    levelOfDetail=detail if shown else "", levelOfEmpathy=empathy if shown else "",
                                    frequencyOfUse=frequency if shown else ""))
                description = f"Synthetic drive {session}, event {incident}: the vehicle stopped at a marked line."
                text = "I stopped at the line." if session == 1 else "I stopped at the marked line before moving on."
                history = "No previous sessions."
                if session > 1:
                    earlier_shown, d, e, f, earlier_description = previous[context]
                    match = "clean_exact_match" if earlier_shown else "missing_previous_review"
                    transitions.append(dict(participantId=pid, fromSession=session - 1, toSession=session,
                        previousIncidentId=incident, eventCriticality=criticality, trafficDensity=traffic,
                        roadType=road, reviewMatchStatus=match, levelOfDetail=d if earlier_shown else "",
                        levelOfEmpathy=e if earlier_shown else "", frequencyOfUse=f if earlier_shown else ""))
                    if earlier_shown:
                        history = (f"Previous Sessions Feedback:\nSession {session-1} |\n  Incident {incident}\n"
                                   f"    Description: {earlier_description}\n"
                                   f"    - Event Criticality: {('Low','High')[criticality]}\n"
                                   f"    - Traffic Density: {('Low','High')[traffic]}\n"
                                   f"    - Road Type: {('Urban','Highway')[road]}\n"
                                   f"    - Level of Detail Feedback: {d}\n    - Level of Empathy Feedback: {e}\n"
                                   f"    - Frequency of Use Feedback: {f}")
                prompt = (f"Synthetic demonstration.\nIncident:\n- Type: Stop\n- Description: {description}\n"
                          f"- Technical details: Marked stop line.\nConstraints:\n- Max sentences: 2\n"
                          f"{history}\nReturn format:\ninput, instructions, type, reasoning")
                explanations.append(dict(**common, incidentId=incident, userPrompt=prompt, input=text,
                    instruction="Speak calmly." if shown else "DONT SPEAK", type=shown, responseAudioPath="",
                    Reasoning="Fictional example to illustrate the survey display."))
                previous[context] = (shown, ("less","keep","more")[detail-1],
                                     ("less","keep","more")[empathy-1], ("keep","less","never")[frequency-1], description)
    directory.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=directory.parent) as temporary:
        staging = Path(temporary) / "csv"
        staging.mkdir()
        for name, rows in zip(names, (ratings, explanations, transitions)):
            with (staging / name).open("w", encoding="utf-8", newline="") as handle:
                writer = csv.DictWriter(handle, fieldnames=list(rows[0]))
                writer.writeheader()
                writer.writerows(rows)
        try:
            staging.rename(directory)
        except OSError:
            if not all((directory / name).is_file() for name in names):
                raise
    return directory
