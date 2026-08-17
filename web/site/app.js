/* FireWing.pro front-end.
 *
 * Vanilla JS on purpose: the site is a thin shell over the master server API, and a
 * build step would make self-hosting the whole stack harder than it needs to be.
 */

const API = window.FW_API ?? 'https://api.firewing.pro';

const state = {
  servers: [],
  token: null,
  profile: null,
};

const $ = (sel) => document.querySelector(sel);
const $$ = (sel) => Array.from(document.querySelectorAll(sel));

// ------------------------------------------------------------------------------ api

async function api(path, { method = 'GET', body, auth = false } = {}) {
  const headers = { 'Content-Type': 'application/json' };
  if (auth && state.token) headers.Authorization = `Bearer ${state.token}`;

  const response = await fetch(API + path, {
    method,
    headers,
    body: body ? JSON.stringify(body) : undefined,
  });

  const text = await response.text();
  const data = text ? JSON.parse(text) : {};

  if (!response.ok) throw new Error(data.error ?? `${response.status} ${response.statusText}`);
  return data;
}

// -------------------------------------------------------------------------- servers

function renderServers() {
  const query = $('#filter-search').value.trim().toLowerCase();
  const region = $('#filter-region').value;
  const notEmpty = $('#filter-notempty').checked;

  const rows = state.servers.filter((s) => {
    if (region && s.region !== region) return false;
    if (notEmpty && s.players === 0) return false;
    if (!query) return true;
    return [s.name, s.mapName, s.gameMode].some((f) => (f ?? '').toLowerCase().includes(query));
  });

  const tbody = $('#server-rows');

  if (rows.length === 0) {
    tbody.innerHTML = '<tr><td colspan="6" class="muted">Eşleşen sunucu yok.</td></tr>';
    return;
  }

  tbody.innerHTML = '';
  for (const s of rows) {
    const tr = document.createElement('tr');

    // Built with DOM APIs rather than innerHTML: server names are user-controlled,
    // and this is the one place attacker-supplied text reaches the page.
    const name = document.createElement('td');
    name.textContent = (s.passworded ? '🔒 ' : '') + s.name;
    if (s.official) {
      const badge = document.createElement('span');
      badge.className = 'badge';
      badge.textContent = 'resmî';
      name.append(' ', badge);
    }
    tr.append(name);

    for (const value of [s.gameMode, s.mapName, (s.region ?? '').toUpperCase()]) {
      const td = document.createElement('td');
      td.textContent = value || '—';
      tr.append(td);
    }

    const players = document.createElement('td');
    players.className = 'num';
    players.textContent = `${s.players}/${s.maxPlayers}`;
    tr.append(players);

    const action = document.createElement('td');
    const join = document.createElement('a');
    join.className = 'primary small';
    // Custom protocol handler registered by the launcher installer.
    join.href = `firewing://connect/${encodeURIComponent(s.address)}`;
    join.textContent = 'Katıl';
    action.append(join);
    tr.append(action);

    tbody.append(tr);
  }
}

async function refreshServers() {
  try {
    const data = await api('/api/servers');
    state.servers = data.servers ?? [];
    renderServers();
  } catch (err) {
    $('#server-rows').innerHTML = `<tr><td colspan="6" class="muted">Liste alınamadı: ${err.message}</td></tr>`;
  }
}

async function refreshStats() {
  try {
    const stats = await api('/api/stats');
    $('#stat-servers').textContent = stats.servers;
    $('#stat-players').textContent = stats.players;
  } catch {
    // Stats are decorative — a failure here should not look like an outage.
  }
}

async function refreshWorkshop() {
  const container = $('#workshop-list');
  try {
    const { maps } = await api('/api/workshop/maps');
    if (!maps?.length) {
      container.innerHTML = '<p class="muted">Henüz harita yayınlanmadı.</p>';
      return;
    }

    container.innerHTML = '';
    for (const map of maps) {
      const card = document.createElement('article');
      card.className = 'card';

      const title = document.createElement('h3');
      title.textContent = map.display_name;
      card.append(title);

      const author = document.createElement('p');
      author.className = 'muted';
      author.textContent = `${map.username} · ${map.downloads} indirme`;
      card.append(author);

      const link = document.createElement('a');
      link.className = 'ghost';
      link.href = `${API}/api/workshop/maps/${map.id}/download`;
      link.textContent = '.fwmap indir';
      card.append(link);

      container.append(card);
    }
  } catch (err) {
    container.innerHTML = `<p class="muted">Atölye yüklenemedi: ${err.message}</p>`;
  }
}

// ----------------------------------------------------------------------------- auth

let modalMode = 'login';

function openModal(mode) {
  modalMode = mode;
  $('#modal-title').textContent = mode === 'login' ? 'Giriş Yap' : 'Hesap Oluştur';
  $('#modal').hidden = false;
  $('#auth-error').hidden = true;

  $$('.reg-only').forEach((el) => { el.style.display = mode === 'register' ? '' : 'none'; });
  $$('.login-only').forEach((el) => { el.style.display = mode === 'login' ? '' : 'none'; });

  // Only the visible fields should be required, otherwise the hidden half blocks submit.
  $('[name=username]').required = mode === 'register';
  $('[name=email]').required = mode === 'register';
  $('[name=identifier]').required = mode === 'login';
}

function closeModal() {
  $('#modal').hidden = true;
  $('#auth-form').reset();
}

async function submitAuth(event) {
  event.preventDefault();
  const form = new FormData(event.target);
  const errorEl = $('#auth-error');
  errorEl.hidden = true;

  try {
    const data = modalMode === 'login'
      ? await api('/api/auth/login', {
          method: 'POST',
          body: { identifier: form.get('identifier'), password: form.get('password') },
        })
      : await api('/api/auth/register', {
          method: 'POST',
          body: {
            username: form.get('username'),
            email: form.get('email'),
            password: form.get('password'),
          },
        });

    // Access token stays in memory only; the refresh token is what survives a reload.
    state.token = data.token;
    state.profile = data.profile;
    localStorage.setItem('fw_refresh', data.refreshToken);

    closeModal();
    renderAccount();
  } catch (err) {
    errorEl.textContent = err.message;
    errorEl.hidden = false;
  }
}

async function restoreSession() {
  const refreshToken = localStorage.getItem('fw_refresh');
  if (!refreshToken) return;

  try {
    const data = await api('/api/auth/refresh', { method: 'POST', body: { refreshToken } });
    state.token = data.token;
    state.profile = data.profile;
    localStorage.setItem('fw_refresh', data.refreshToken);
    renderAccount();
  } catch {
    localStorage.removeItem('fw_refresh');
  }
}

function renderAccount() {
  const container = $('#account');
  container.innerHTML = '';

  if (!state.profile) {
    for (const [mode, label, cls] of [['login', 'Giriş', 'ghost'], ['register', 'Kayıt Ol', 'primary']]) {
      const button = document.createElement('button');
      button.className = cls;
      button.textContent = label;
      button.addEventListener('click', () => openModal(mode));
      container.append(button);
    }
  } else {
    const who = document.createElement('span');
    who.className = 'who';
    who.textContent = state.profile.username;
    container.append(who);

    const out = document.createElement('button');
    out.className = 'ghost';
    out.textContent = 'Çıkış';
    out.addEventListener('click', () => {
      state.token = null;
      state.profile = null;
      localStorage.removeItem('fw_refresh');
      renderAccount();
    });
    container.append(out);
  }

  const editorButton = $('#download-editor');
  editorButton.disabled = !state.profile;
  editorButton.textContent = state.profile
    ? 'FWEditör Installer\'ı İndir'
    : 'Giriş yaparak indir';
}

// ----------------------------------------------------------------------------- init

document.addEventListener('DOMContentLoaded', () => {
  $$('[data-open]').forEach((el) => el.addEventListener('click', () => openModal(el.dataset.open)));
  $('[data-close]').addEventListener('click', closeModal);
  $('#auth-form').addEventListener('submit', submitAuth);

  $('#refresh').addEventListener('click', refreshServers);
  ['#filter-search', '#filter-region', '#filter-notempty'].forEach((sel) =>
    $(sel).addEventListener('input', renderServers));

  $('#download-editor').addEventListener('click', () => {
    if (state.profile) window.location.href = '/dl/FWEditorSetup.exe';
  });

  renderAccount();
  restoreSession();
  refreshServers();
  refreshStats();
  refreshWorkshop();

  // The list is the point of the page, so keep it live without a manual refresh.
  setInterval(refreshServers, 30_000);
  setInterval(refreshStats, 30_000);
});
