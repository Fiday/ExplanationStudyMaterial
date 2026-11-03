'use strict';

async function postJSON(url, body) {
  const response = await fetch(url, {
    method: 'POST',
    headers: {'Content-Type': 'application/json'},
    body: JSON.stringify(body),
    credentials: 'same-origin'
  });
  let payload = {};
  try { payload = await response.json(); } catch (_) {}
  if (!response.ok) {
    throw new Error(payload.detail || 'The request could not be completed.');
  }
  return payload;
}

const consent = document.getElementById('consent');
const startButton = document.getElementById('start-button');
const startError = document.getElementById('start-error');
if (consent && startButton) {
  consent.addEventListener('change', () => {
    startButton.disabled = !consent.checked;
  });
  startButton.addEventListener('click', async () => {
    startButton.disabled = true;
    startError.textContent = '';
    try {
      const result = await postJSON('/api/start', {consent: consent.checked});
      window.location.assign(result.next);
    } catch (error) {
      startError.textContent = error.message;
      startButton.disabled = !consent.checked;
    }
  });
}

const resumeButton = document.getElementById('resume-button');
const resumeCode = document.getElementById('resume-code');
const resumeError = document.getElementById('resume-error');
if (resumeButton && resumeCode) {
  const resume = async () => {
    resumeButton.disabled = true;
    resumeError.textContent = '';
    try {
      const result = await postJSON('/api/resume', {
        resume_code: resumeCode.value.trim().toUpperCase()
      });
      window.location.assign(result.next);
    } catch (error) {
      resumeError.textContent = error.message;
      resumeButton.disabled = false;
    }
  };
  resumeButton.addEventListener('click', resume);
  resumeCode.addEventListener('keydown', event => {
    if (event.key === 'Enter') resume();
  });
}

const forgetButton = document.getElementById('forget-button');
if (forgetButton) {
  forgetButton.addEventListener('click', async () => {
    forgetButton.disabled = true;
    try {
      const result = await postJSON('/api/forget', {});
      window.location.assign(result.next);
    } catch (_) {
      forgetButton.disabled = false;
    }
  });
}
