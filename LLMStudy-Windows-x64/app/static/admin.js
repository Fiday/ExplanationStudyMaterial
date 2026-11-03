'use strict';

const saveButton = document.getElementById('save-settings');
const message = document.getElementById('admin-message');

saveButton.addEventListener('click', async () => {
  saveButton.disabled = true;
  message.textContent = '';
  message.className = 'status-message';
  const activeTransitions = [];
  if (document.getElementById('transition-12').checked) activeTransitions.push('1-2');
  if (document.getElementById('transition-23').checked) activeTransitions.push('2-3');

  try {
    const response = await fetch('/admin/api/settings', {
      method: 'POST',
      credentials: 'same-origin',
      headers: {'Content-Type': 'application/json'},
      body: JSON.stringify({
        comparisons_per_participant: Number(document.getElementById('comparison-count').value),
        attention_checks_per_participant: Number(document.getElementById('attention-check-count').value),
        active_transitions: activeTransitions,
        study_open: document.getElementById('study-open').checked
      })
    });
    const payload = await response.json();
    if (!response.ok) throw new Error(payload.detail || 'Could not save settings.');
    message.textContent = 'Settings saved. They will apply to new participants.';
    message.style.color = 'var(--success)';
  } catch (error) {
    message.textContent = error.message;
    message.style.color = 'var(--danger)';
  } finally {
    saveButton.disabled = false;
  }
});
