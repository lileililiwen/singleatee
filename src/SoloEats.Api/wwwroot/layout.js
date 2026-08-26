// Shared header/footer/dark-mode for SPA pages (import/fridge/planner/settings/dashboard).
// Razor content pages (home/legal) render the same markup server-side.
(function () {
  const authed = !!localStorage.getItem('token');
  const here = location.pathname;

  // --- Dark mode ---
  const saved = localStorage.getItem('theme');
  if (saved === 'dark' || (!saved && matchMedia('(prefers-color-scheme:dark)').matches))
    document.documentElement.setAttribute('data-theme', 'dark');

  // --- Skip link ---
  const skip = document.createElement('a');
  skip.href = '#main-content';
  skip.className = 'skip-link';
  skip.textContent = 'Skip to main content';
  document.body.prepend(skip);

  // --- Header ---
  const header = document.createElement('header');
  header.className = 'topbar';
  header.setAttribute('role', 'banner');
  header.innerHTML = `
    <a class="brand" href="/">SoloEats</a>
    <nav aria-label="Main navigation">
      <a href="/" ${here === '/' ? 'aria-current="page"' : ''}>Home</a>
      <a href="/import.html" ${here === '/import.html' ? 'aria-current="page"' : ''}>Import</a>
      <a href="/fridge.html" ${here === '/fridge.html' ? 'aria-current="page"' : ''}>Fridge</a>
      <a href="/planner.html" ${here === '/planner.html' ? 'aria-current="page"' : ''}>Plan</a>
      ${authed ? `<a href="/dashboard.html" ${here === '/dashboard.html' ? 'aria-current="page"' : ''}>Dashboard</a>` : ''}
      <a href="/settings.html" ${here === '/settings.html' ? 'aria-current="page"' : ''}>${authed ? 'Settings' : 'Sign in'}</a>
      <button id="theme-toggle" class="btn-ghost" aria-label="Toggle dark mode" style="padding:4px;line-height:1;background:none;border:0;cursor:pointer;color:inherit;"></button>
    </nav>`;

  // --- Footer ---
  const footer = document.createElement('footer');
  footer.setAttribute('role', 'contentinfo');
  footer.innerHTML = `
    <div>
      <a href="/privacy">Privacy Policy</a> ·
      <a href="/terms">Terms of Service</a> ·
      <a href="/refund">Refund Policy</a>
    </div>
    <small>&copy; 2026 SoloEats &mdash; cooking for one, without the waste.</small>`;

  function mount() {
    document.body.prepend(header);
    document.body.append(footer);

    // Mark main content
    const main = document.querySelector('main');
    if (main) main.id = 'main-content';

    // Dark mode toggle
    const btn = document.getElementById('theme-toggle');
    function updateToggleIcon() {
      const dark = document.documentElement.getAttribute('data-theme') === 'dark';
      if (window.icons) btn.innerHTML = icons.get(dark ? 'sun' : 'moon', 18);
      else btn.textContent = dark ? '\u2600' : '\u263E';
    }
    updateToggleIcon();
    btn.addEventListener('click', () => {
      const dark = document.documentElement.getAttribute('data-theme') === 'dark';
      if (dark) {
        document.documentElement.removeAttribute('data-theme');
        localStorage.setItem('theme', 'light');
      } else {
        document.documentElement.setAttribute('data-theme', 'dark');
        localStorage.setItem('theme', 'dark');
      }
      updateToggleIcon();
    });
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', mount);
  else mount();

  if ('serviceWorker' in navigator) {
    addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => {}));
  }
})();
