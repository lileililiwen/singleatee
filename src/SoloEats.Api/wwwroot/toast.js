// toast.js — lightweight toast notifications
// Usage: toast.show(message, type) where type = 'success' | 'error' | 'info'
(function() {
  const MAX_VISIBLE = 3;
  const DURATIONS = { success: 4000, error: 6000, info: 4000 };
  let container;

  function ensureContainer() {
    if (container) return;
    container = document.createElement('div');
    container.className = 'toast-container';
    container.setAttribute('role', 'status');
    container.setAttribute('aria-live', 'polite');
    document.body.appendChild(container);
  }

  function show(message, type = 'info') {
    ensureContainer();
    const toast = document.createElement('div');
    toast.className = `toast toast-${type}`;

    const text = document.createElement('span');
    text.textContent = message;
    toast.appendChild(text);

    const dismiss = document.createElement('button');
    dismiss.className = 'toast-dismiss';
    dismiss.innerHTML = '&times;';
    dismiss.setAttribute('aria-label', 'Dismiss');
    dismiss.onclick = () => remove(toast);
    toast.appendChild(dismiss);

    container.appendChild(toast);

    // Limit visible toasts
    while (container.children.length > MAX_VISIBLE) {
      remove(container.firstElementChild);
    }

    // Auto-dismiss
    const dur = DURATIONS[type] || DURATIONS.info;
    setTimeout(() => remove(toast), dur);
  }

  function remove(el) {
    if (!el || !el.parentNode) return;
    el.style.opacity = '0';
    el.style.transform = 'translateY(8px)';
    el.style.transition = 'opacity 150ms ease, transform 150ms ease';
    setTimeout(() => el.remove(), 150);
  }

  window.toast = { show };
})();
