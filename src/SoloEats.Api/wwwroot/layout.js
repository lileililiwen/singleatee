// Shared header/footer injection for the standalone app pages (import/fridge/planner/settings/dashboard).
// Razor content pages (home/legal) render the same markup server-side.
(function () {
  const authed = !!localStorage.getItem('token');

  const header = document.createElement('header');
  header.className = 'topbar';
  header.innerHTML = `
    <a class="brand" href="/">SoloEats</a>
    <nav>
      <a href="/">Home</a>
      <a href="/import.html">Import</a>
      <a href="/fridge.html">Fridge</a>
      <a href="/planner.html">Plan</a>
      ${authed ? '<a href="/dashboard.html">Dashboard</a>' : ''}
      <a href="/settings.html">${authed ? 'Settings' : 'Sign in'}</a>
    </nav>`;

  const footer = document.createElement('footer');
  footer.innerHTML = `
    <div>
      <a href="/privacy">Privacy Policy</a> ·
      <a href="/terms">Terms of Service</a> ·
      <a href="/refund">Refund Policy</a>
    </div>
    <small>© 2026 SoloEats — cooking for one, without the waste.</small>`;

  function mount() {
    document.body.prepend(header);
    document.body.append(footer);
    // Highlight current page.
    const here = location.pathname;
    for (const a of header.querySelectorAll('a')) {
      if (a.getAttribute('href') === here) a.classList.add('active');
    }
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', mount);
  else mount();

  if ('serviceWorker' in navigator) {
    addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => {}));
  }
})();
