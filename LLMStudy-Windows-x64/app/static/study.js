'use strict';

const loadingCard = document.getElementById('loading-card');
const comparisonPhase = document.getElementById('comparison-phase');
const partTwoInfoPhase = document.getElementById('part-two-info-phase');
const reasoningPhase = document.getElementById('reasoning-phase');
const progressText = document.getElementById('progress-text');
const progressFill = document.getElementById('progress-fill');
const scenarioText = document.getElementById('scenario-text');

const incidentA = document.getElementById('incident-a');
const incidentB = document.getElementById('incident-b');
const explanationA = document.getElementById('explanation-a');
const explanationB = document.getElementById('explanation-b');
const detailSlider = document.getElementById('detail-slider');
const empathySlider = document.getElementById('empathy-slider');
const detailOutput = document.getElementById('detail-output');
const empathyOutput = document.getElementById('empathy-output');
const comparisonSubmit = document.getElementById('comparison-submit');
const comparisonError = document.getElementById('comparison-error');
const attentionInstructionCard = document.getElementById('attention-instruction-card');
const attentionInstructionText = document.getElementById('attention-instruction-text');

const reviewedResponseLabel = document.getElementById('reviewed-response-label');
const reviewIncidentType = document.getElementById('review-incident-type');
const reviewIncidentDescription = document.getElementById('review-incident-description');
const reviewTechnicalDetails = document.getElementById('review-technical-details');
const reviewHistorySessions = document.getElementById('review-history-sessions');
const reviewHistoryEmpty = document.getElementById('review-history-empty');
const deliveryType = document.getElementById('delivery-type');
const audioContainer = document.getElementById('audio-container');
const generatedAudio = document.getElementById('generated-audio');
const audioUnavailable = document.getElementById('audio-unavailable');
const reviewOutputTranscript = document.getElementById('review-output-transcript');
const reviewSpeakingInstruction = document.getElementById('review-speaking-instruction');
const reviewReasoning = document.getElementById('review-reasoning');
const plausibilitySlider = document.getElementById('plausibility-slider');
const plausibilityOutput = document.getElementById('plausibility-output');
const plausibilitySubmit = document.getElementById('plausibility-submit');
const plausibilityError = document.getElementById('plausibility-error');
const partTwoInfoContinue = document.getElementById('part-two-info-continue');

let trialId = null;
let stageStarted = 0;
let detailTouched = false;
let empathyTouched = false;
let plausibilityTouched = false;
let pendingReasoningTrial = null;
let partTwoStarted = false;

const resumeCodeValue = (
  document.getElementById('resume-code-display')?.textContent || 'anonymous'
).trim();
const partTwoInfoStorageKey =
  `llm-pairwise-study:${resumeCodeValue}:part-two-info-seen`;

function hasSeenPartTwoInfo() {
  try {
    return window.localStorage.getItem(partTwoInfoStorageKey) === '1';
  } catch (_) {
    return false;
  }
}

function markPartTwoInfoSeen() {
  try {
    window.localStorage.setItem(partTwoInfoStorageKey, '1');
  } catch (_) {
    // The card can still be used when browser storage is unavailable.
  }
}

const comparisonLabels = {
  '-3': 'Response A much higher',
  '-2': 'Response A higher',
  '-1': 'Response A slightly higher',
  '0': 'About equal',
  '1': 'Response B slightly higher',
  '2': 'Response B higher',
  '3': 'Response B much higher'
};

const plausibilityLabels = {
  '1': '1 — Completely illogical or implausible',
  '2': '2 — Very implausible',
  '3': '3 — Somewhat implausible',
  '4': '4 — Neither implausible nor plausible',
  '5': '5 — Somewhat plausible',
  '6': '6 — Very plausible',
  '7': '7 — Completely logical and plausible'
};

function setVisiblePhase(phase) {
  loadingCard.classList.add('hidden');
  comparisonPhase.classList.toggle('hidden', phase !== 'comparison');
  partTwoInfoPhase.classList.toggle('hidden', phase !== 'part-two-info');
  reasoningPhase.classList.toggle('hidden', phase !== 'reasoning');
}

function updateComparisonSubmitState() {
  comparisonSubmit.disabled = !(detailTouched && empathyTouched);
}

function touchDetail() {
  detailTouched = true;
  detailOutput.textContent = comparisonLabels[String(detailSlider.value)];
  updateComparisonSubmitState();
}

function touchEmpathy() {
  empathyTouched = true;
  empathyOutput.textContent = comparisonLabels[String(empathySlider.value)];
  updateComparisonSubmitState();
}

function touchPlausibility() {
  plausibilityTouched = true;
  plausibilityOutput.textContent = plausibilityLabels[String(plausibilitySlider.value)];
  plausibilitySubmit.disabled = false;
}

['input', 'change', 'pointerdown'].forEach(eventName => {
  detailSlider.addEventListener(eventName, touchDetail);
  empathySlider.addEventListener(eventName, touchEmpathy);
  plausibilitySlider.addEventListener(eventName, touchPlausibility);
});

// The middle value can be chosen without moving the slider.
for (const [slider, select] of [
  [detailSlider, touchDetail], [empathySlider, touchEmpathy], [plausibilitySlider, touchPlausibility]
]) {
  slider.addEventListener('keydown', event => {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      select();
    }
  });
}

async function fetchJSON(url, options = {}) {
  const response = await fetch(url, {credentials: 'same-origin', ...options});
  let payload = {};
  try { payload = await response.json(); } catch (_) {}
  if (!response.ok) throw new Error(payload.detail || 'The request could not be completed.');
  return payload;
}

function resetComparisonRatings() {
  detailSlider.value = 0;
  empathySlider.value = 0;
  detailTouched = false;
  empathyTouched = false;
  detailOutput.textContent = 'Not rated';
  empathyOutput.textContent = 'Not rated';
  comparisonSubmit.disabled = true;
  comparisonError.textContent = '';
}

function resetPlausibilityRating() {
  plausibilitySlider.value = 4;
  plausibilityTouched = false;
  plausibilityOutput.textContent = 'Not rated';
  plausibilitySubmit.disabled = true;
  plausibilityError.textContent = '';
}

function updateCommonTrialInformation(trial) {
  let completedInPart = trial.comparisons_completed;
  let currentNumber = Math.min(trial.total_trials, completedInPart + 1);
  let partLabel = 'Part 1 — Comparison';

  if (trial.phase === 'reasoning') {
    completedInPart = trial.plausibility_completed;
    currentNumber = Math.min(trial.total_trials, completedInPart + 1);
    partLabel = 'Part 2 — Plausibility review';
  }

  progressText.textContent = `${partLabel} ${currentNumber} of ${trial.total_trials}`;
  const percent = trial.total_trials > 0
    ? (completedInPart / trial.total_trials) * 100
    : 0;
  progressFill.style.width = `${Math.max(0, Math.min(100, percent))}%`;
  scenarioText.textContent = `Criticality: ${trial.scenario.criticality} · Density: ${trial.scenario.density} · Road: ${trial.scenario.road_type}`;
}

function readableFeedback(value) {
  const text = String(value || '').trim();
  if (!text) return 'No rating recorded';
  return text.charAt(0).toUpperCase() + text.slice(1);
}

function addLabeledValue(parent, label, value) {
  const wrapper = document.createElement('div');
  wrapper.className = 'history-rating';
  const heading = document.createElement('span');
  heading.className = 'history-rating-label';
  heading.textContent = label;
  const content = document.createElement('strong');
  content.textContent = readableFeedback(value);
  wrapper.append(heading, content);
  parent.appendChild(wrapper);
}

function renderMatchingHistory(historySessions) {
  reviewHistorySessions.replaceChildren();
  const sessions = Array.isArray(historySessions) ? historySessions : [];
  reviewHistoryEmpty.classList.toggle('hidden', sessions.length > 0);

  for (const session of sessions) {
    const sessionCard = document.createElement('article');
    sessionCard.className = 'history-session-card';

    const sessionHeading = document.createElement('h3');
    sessionHeading.textContent = `Session ${session.session} ratings`;
    sessionCard.appendChild(sessionHeading);

    const incidents = Array.isArray(session.incidents) ? session.incidents : [];
    for (const incident of incidents) {
      const incidentCard = document.createElement('div');
      incidentCard.className = 'history-incident-card';

      const incidentLabel = document.createElement('div');
      incidentLabel.className = 'history-incident-label';
      incidentLabel.textContent = incident.incident_number
        ? `Incident ${incident.incident_number}`
        : 'Matching incident';

      const description = document.createElement('p');
      description.className = 'history-description';
      description.textContent = incident.description || 'No incident description recorded.';

      const scenario = document.createElement('p');
      scenario.className = 'history-scenario';
      const scenarioData = incident.scenario || {};
      scenario.textContent = `Criticality: ${scenarioData.criticality || '—'} · Density: ${scenarioData.density || '—'} · Road: ${scenarioData.road_type || '—'}`;

      const ratings = document.createElement('div');
      ratings.className = 'history-ratings-grid';
      const feedback = incident.feedback || {};
      addLabeledValue(ratings, 'Detail', feedback.detail);
      addLabeledValue(ratings, 'Empathy', feedback.empathy);
      addLabeledValue(ratings, 'Frequency of use', feedback.frequency);

      incidentCard.append(incidentLabel, description, scenario, ratings);
      sessionCard.appendChild(incidentCard);
    }

    reviewHistorySessions.appendChild(sessionCard);
  }
}

function showComparison(trial) {
  const hasAttentionInstruction = Boolean(trial.is_attention_check && trial.attention_instruction);
  attentionInstructionText.textContent = hasAttentionInstruction ? trial.attention_instruction : '';
  attentionInstructionCard.classList.toggle('hidden', !hasAttentionInstruction);
  incidentA.textContent = trial.a.incident_description || '(No incident description available.)';
  explanationA.textContent = trial.a.explanation || '(No explanation available.)';
  incidentB.textContent = trial.b.incident_description || '(No incident description available.)';
  explanationB.textContent = trial.b.explanation || '(No explanation available.)';
  resetComparisonRatings();
  stageStarted = performance.now();
  setVisiblePhase('comparison');
}

function showPartTwoInfo(trial) {
  pendingReasoningTrial = trial;
  progressText.textContent = 'Part 1 complete';
  progressFill.style.width = '100%';
  scenarioText.textContent = 'Part 2 begins when you continue.';
  setVisiblePhase('part-two-info');
}

function showReasoningReview(trial) {
  const review = trial.review;
  reviewedResponseLabel.textContent = `Response ${review.response_label}`;
  reviewIncidentType.textContent = review.incident.type;
  reviewIncidentDescription.textContent = review.incident.description;
  reviewTechnicalDetails.textContent = review.incident.technical_details;
  renderMatchingHistory(review.matching_previous_feedback);
  deliveryType.textContent = review.output.delivery_type;
  reviewOutputTranscript.textContent = review.output.transcript;
  reviewSpeakingInstruction.textContent = review.output.speaking_instruction;
  reviewReasoning.textContent = review.reasoning;

  generatedAudio.pause();
  generatedAudio.removeAttribute('src');
  generatedAudio.load();
  audioContainer.classList.add('hidden');
  audioUnavailable.classList.add('hidden');
  audioUnavailable.textContent = '';

  if (review.output.audio_available && review.output.audio_url) {
    generatedAudio.src = review.output.audio_url;
    audioContainer.classList.remove('hidden');
  } else if (review.output.delivery_type === 'Audio') {
    audioUnavailable.textContent = 'Audio playback is unavailable for this item. Use the transcript below for your rating.';
    audioUnavailable.classList.remove('hidden');
  }

  resetPlausibilityRating();
  stageStarted = performance.now();
  setVisiblePhase('reasoning');
}

async function loadTrial() {
  loadingCard.classList.remove('hidden');
  comparisonPhase.classList.add('hidden');
  partTwoInfoPhase.classList.add('hidden');
  reasoningPhase.classList.add('hidden');
  loadingCard.textContent = 'Loading the next task…';

  try {
    const trial = await fetchJSON('/api/trial/current');
    if (trial.complete) {
      window.location.assign(trial.next || '/complete');
      return;
    }

    trialId = trial.trial_id;
    updateCommonTrialInformation(trial);

    if (trial.phase === 'reasoning') {
      if (partTwoStarted || trial.plausibility_completed > 0 || hasSeenPartTwoInfo()) {
        showReasoningReview(trial);
      } else {
        showPartTwoInfo(trial);
      }
    } else {
      showComparison(trial);
    }
    window.scrollTo({top: 0, behavior: 'instant'});
  } catch (error) {
    loadingCard.textContent = error.message;
    loadingCard.classList.remove('hidden');
  }
}

partTwoInfoContinue.addEventListener('click', () => {
  partTwoStarted = true;
  markPartTwoInfoSeen();

  const trial = pendingReasoningTrial;
  pendingReasoningTrial = null;

  if (!trial) {
    loadTrial();
    return;
  }

  updateCommonTrialInformation(trial);
  showReasoningReview(trial);
  window.scrollTo({top: 0, behavior: 'instant'});
});

comparisonSubmit.addEventListener('click', async () => {
  if (!trialId || !detailTouched || !empathyTouched) return;
  comparisonSubmit.disabled = true;
  comparisonError.textContent = '';
  const elapsedSeconds = Math.max(0, (performance.now() - stageStarted) / 1000);

  try {
    await fetchJSON(`/api/trial/${encodeURIComponent(trialId)}/compare`, {
      method: 'POST',
      headers: {'Content-Type': 'application/json'},
      body: JSON.stringify({
        detail: Number(detailSlider.value),
        empathy: Number(empathySlider.value),
        elapsed_seconds: elapsedSeconds
      })
    });
    await loadTrial();
  } catch (error) {
    comparisonError.textContent = error.message;
    updateComparisonSubmitState();
  }
});

plausibilitySubmit.addEventListener('click', async () => {
  if (!trialId || !plausibilityTouched) return;
  plausibilitySubmit.disabled = true;
  plausibilityError.textContent = '';
  const elapsedSeconds = Math.max(0, (performance.now() - stageStarted) / 1000);

  try {
    const result = await fetchJSON(`/api/trial/${encodeURIComponent(trialId)}/plausibility`, {
      method: 'POST',
      headers: {'Content-Type': 'application/json'},
      body: JSON.stringify({
        plausibility: Number(plausibilitySlider.value),
        elapsed_seconds: elapsedSeconds
      })
    });
    if (result.complete) {
      window.location.assign(result.next || '/complete');
      return;
    }
    await loadTrial();
  } catch (error) {
    plausibilityError.textContent = error.message;
    plausibilitySubmit.disabled = false;
  }
});

loadTrial();
