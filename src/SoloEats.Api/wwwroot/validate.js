// validate.js — inline form validation with accessible error messages
// Usage: <form data-validate> with per-field validators
(function() {
  const validators = {
    email: (v) => {
      if (!v) return 'Email is required.';
      if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(v)) return 'Enter a valid email address.';
      return null;
    },
    password: (v) => {
      if (!v) return 'Password is required.';
      if (v.length < 8) return 'Password must be at least 8 characters.';
      return null;
    },
    required: (v, label) => {
      if (!v || !v.trim()) return `${label || 'This field'} is required.`;
      return null;
    },
    positiveNumber: (v, label) => {
      const n = Number(v);
      if (!v) return `${label || 'This field'} is required.`;
      if (isNaN(n) || n <= 0) return `${label || 'This field'} must be a positive number.`;
      return null;
    },
    range: (v, min, max, label) => {
      const n = Number(v);
      if (v && (isNaN(n) || n < min || n > max)) return `${label || 'Value'} must be between ${min} and ${max}.`;
      return null;
    },
    barcode: (v) => {
      if (v && ![8, 12, 13, 14].includes(v.replace(/\D/g, '').length)) return 'Barcode must be 8, 12, 13, or 14 digits.';
      return null;
    },
    url: (v) => {
      if (!v) return 'URL is required.';
      try { new URL(v); return null; } catch { return 'Enter a valid URL.'; }
    }
  };

  function showError(input, message) {
    clearError(input);
    input.setAttribute('aria-invalid', 'true');
    const errorId = input.id + '-error';
    let errorEl = document.getElementById(errorId);
    if (!errorEl) {
      errorEl = document.createElement('p');
      errorEl.id = errorId;
      errorEl.className = 'field-error';
      errorEl.setAttribute('role', 'alert');
      input.parentNode.insertBefore(errorEl, input.nextSibling);
    }
    errorEl.textContent = message;
    input.setAttribute('aria-describedby', errorId);
  }

  function clearError(input) {
    input.removeAttribute('aria-invalid');
    input.removeAttribute('aria-describedby');
    const errorEl = document.getElementById(input.id + '-error');
    if (errorEl) errorEl.remove();
  }

  function validateField(input) {
    const rules = input.dataset.validate;
    if (!rules) return true;

    let error = null;
    for (const rule of rules.split('|')) {
      const [name, ...args] = rule.split(':');
      const val = input.value;
      const label = input.dataset.label || input.placeholder || 'This field';

      switch (name) {
        case 'required': error = validators.required(val, label); break;
        case 'email': error = validators.email(val); break;
        case 'password': error = validators.password(val); break;
        case 'positiveNumber': error = validators.positiveNumber(val, label); break;
        case 'range': error = validators.range(val, Number(args[0]), Number(args[1]), label); break;
        case 'barcode': error = validators.barcode(val); break;
        case 'url': error = validators.url(val); break;
      }
      if (error) break;
    }

    if (error) { showError(input, error); return false; }
    clearError(input);
    return true;
  }

  function showSummary(form, errors) {
    let summary = form.querySelector('.form-summary');
    if (!summary) {
      summary = document.createElement('div');
      summary.className = 'alert form-summary';
      summary.setAttribute('role', 'alert');
      summary.setAttribute('tabindex', '-1');
      form.insertBefore(summary, form.firstChild);
    }
    summary.innerHTML = `<strong>Please fix ${errors.length} error(s):</strong><ul>${
      errors.map(e => `<li><a href="#${e.id}">${e.message}</a></li>`).join('')
    }</ul>`;
    summary.focus();
  }

  function clearSummary(form) {
    const s = form.querySelector('.form-summary');
    if (s) s.remove();
  }

  // Wire up all forms with data-validate
  document.addEventListener('DOMContentLoaded', () => {
    for (const form of document.querySelectorAll('form[data-validate]')) {
      // Blur validation
      for (const input of form.querySelectorAll('[data-validate]')) {
        input.addEventListener('blur', () => validateField(input));
        input.addEventListener('input', () => {
          if (input.getAttribute('aria-invalid') === 'true') validateField(input);
        });
      }

      // Submit validation
      form.addEventListener('submit', (e) => {
        const errors = [];
        for (const input of form.querySelectorAll('[data-validate]')) {
          if (!validateField(input)) {
            errors.push({ id: input.id, message: document.getElementById(input.id + '-error')?.textContent || 'Invalid' });
          }
        }
        if (errors.length) {
          e.preventDefault();
          showSummary(form, errors);
        } else {
          clearSummary(form);
        }
      });
    }
  });

  window.formValidate = { validateField, showError, clearError };
})();
