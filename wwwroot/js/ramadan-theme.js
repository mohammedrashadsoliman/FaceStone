/* ==========================================================================
   FACESTONE RAMADAN DECORATIONS MODULE (رمضان كريم 🌙)
   Crisp vector-sharp SVG art & lightweight GPU-friendly animations:
     • Hanging Ramadan Lanterns (فوانيس رمضان) with gentle sway & gold glow
     • Crescent Moon & Glowing Stars (الهلال والنجوم)
     • Friendly modern Ramadan lantern-bearer character & smiling fanous
     • Greeting banner: "رمضان كريم 🌙" + "كل عام وأنتم بخير..."
   100% pointer-events: none on every decorative layer, RTL-safe,
   mobile/PWA responsive, respects prefers-reduced-motion, hidden in print.
   ========================================================================== */
(function () {
  'use strict';

  if (window.__fsRamadanInitialized) return;
  window.__fsRamadanInitialized = true;

  const PREF_KEY = 'facestone_ramadan_decor_paused';

  let uid = 0;
  function nextId(prefix) {
    uid += 1;
    return `${prefix}_${uid}`;
  }

  // Crisp glowing Ramadan Lantern (Fanous) SVG
  function fanousSvg(x, y, scale, bodyColor1, bodyColor2) {
    const g = nextId('fsLan');
    const c1 = bodyColor1 || '#FACC15';
    const c2 = bodyColor2 || '#B48100';
    return `
      <g transform="translate(${x},${y}) scale(${scale})">
        <g class="fs-ram-lantern-item">
          <line x1="0" y1="0" x2="0" y2="10" stroke="#D4A100" stroke-width="1.3"/>
          <circle cx="0" cy="24" r="16" fill="url(#${g}Glow)" class="fs-ram-lantern-glow"/>
          <!-- Dome cap -->
          <path d="M-8 14 C-6 8, 6 8, 8 14 Z" fill="${c2}" stroke="#FEF08A" stroke-width="0.6"/>
          <circle cx="0" cy="8.5" r="2" fill="#FEF08A"/>
          <!-- Glass body -->
          <path d="M-9 14 L9 14 L7 31 L-7 31 Z" fill="url(#${g}Glass)" stroke="${c2}" stroke-width="1.1"/>
          <!-- Arched window ribs -->
          <path d="M-3.5 14 L-2.8 31 M3.5 14 L2.8 31" stroke="${c2}" stroke-width="0.9" opacity="0.8"/>
          <path d="M-3 22 C-2 18, 2 18, 3 22" stroke="#FEF9C3" stroke-width="0.9" fill="none" opacity="0.8"/>
          <!-- Base -->
          <path d="M-8 31 L8 31 L10 35 L-10 35 Z" fill="${c1}" stroke="${c2}" stroke-width="0.7"/>
          <circle cx="0" cy="37" r="1.8" fill="#FACC15"/>
        </g>
        <defs>
          <radialGradient id="${g}Glow" cx="50%" cy="50%" r="50%">
            <stop offset="0%" stop-color="#FEF08A" stop-opacity="0.58"/>
            <stop offset="100%" stop-color="#F5C400" stop-opacity="0"/>
          </radialGradient>
          <linearGradient id="${g}Glass" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="#FEF9C3"/>
            <stop offset="55%" stop-color="${c1}"/>
            <stop offset="100%" stop-color="${c2}"/>
          </linearGradient>
        </defs>
      </g>`;
  }

  // Crescent Moon & Stars SVG
  function crescentMoonSvg(className) {
    const p = nextId('fsMoon');
    return `
      <svg class="${className || ''}" viewBox="0 0 110 110" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <linearGradient id="${p}Gold" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stop-color="#FEF9C3"/>
            <stop offset="45%" stop-color="#FACC15"/>
            <stop offset="100%" stop-color="#B48100"/>
          </linearGradient>
          <radialGradient id="${p}Halo" cx="50%" cy="50%" r="50%">
            <stop offset="0%" stop-color="#FEF08A" stop-opacity="0.38"/>
            <stop offset="100%" stop-color="#F5C400" stop-opacity="0"/>
          </radialGradient>
        </defs>
        <circle cx="52" cy="54" r="46" fill="url(#${p}Halo)"/>
        <path d="M68 18 C43 18, 24 37, 24 62 C24 81, 36 96, 54 101 C37 93, 30 74, 37 54 C43 36, 58 24, 76 23 C73 20, 71 18, 68 18 Z"
              fill="url(#${p}Gold)" transform="rotate(-14 55 55)"/>
        <!-- Twinkling stars -->
        <path class="fs-ram-star-dot" d="M78 34 L80.5 40 L87 40.5 L82 44.5 L83.5 51 L78 47.5 L72.5 51 L74 44.5 L69 40.5 L75.5 40 Z" fill="#FEF08A"/>
        <path class="fs-ram-star-dot" d="M90 60 L91.8 64 L96 64.3 L92.8 67 L93.8 71 L90 68.8 L86.2 71 L87.2 67 L84 64.3 L88.2 64 Z" fill="#FACC15"/>
        <circle class="fs-ram-star-dot" cx="68" cy="64" r="2.2" fill="#FFFFFF"/>
        <circle class="fs-ram-star-dot" cx="30" cy="26" r="1.8" fill="#FEF08A"/>
      </svg>`;
  }

  // Friendly Modern Ramadan Fanous Character holding a small glowing star
  function ramadanCharacterSvg(className) {
    const p = nextId('fsChar');
    return `
      <svg class="${className || ''}" viewBox="0 0 150 165" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <linearGradient id="${p}Robe" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stop-color="#106954"/>
            <stop offset="100%" stop-color="#063B2F"/>
          </linearGradient>
          <linearGradient id="${p}Gold" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="#FEF9C3"/>
            <stop offset="55%" stop-color="#FACC15"/>
            <stop offset="100%" stop-color="#B48100"/>
          </linearGradient>
          <radialGradient id="${p}Glow" cx="50%" cy="50%" r="50%">
            <stop offset="0%" stop-color="#FEF08A" stop-opacity="0.72"/>
            <stop offset="100%" stop-color="#F5C400" stop-opacity="0"/>
          </radialGradient>
          <radialGradient id="${p}Skin" cx="50%" cy="40%" r="55%">
            <stop offset="0%" stop-color="#F5D3B3"/>
            <stop offset="100%" stop-color="#E4B48C"/>
          </radialGradient>
        </defs>
        <!-- Soft shadow -->
        <ellipse cx="75" cy="158" rx="44" ry="5.5" fill="rgba(0,0,0,0.32)"/>
        <!-- Modern Emerald Thobe / Vest -->
        <path d="M38 156 C38 112, 50 92, 75 92 C100 92, 112 112, 112 156 Z" fill="url(#${p}Robe)" stroke="rgba(250,204,21,0.5)" stroke-width="1.2"/>
        <!-- Gold scarf / trim -->
        <path d="M62 94 L75 118 L88 94" stroke="url(#${p}Gold)" stroke-width="4.5" stroke-linecap="round" stroke-linejoin="round" fill="none"/>
        <rect x="72.5" y="116" width="5" height="39" rx="2" fill="url(#${p}Gold)" opacity="0.85"/>
        <!-- Raised arm holding glowing lantern -->
        <path d="M104 108 C118 104, 126 94, 124 80" stroke="url(#${p}Robe)" stroke-width="14" stroke-linecap="round"/>
        <circle cx="124" cy="79" r="6" fill="url(#${p}Skin)"/>
        <!-- Glowing mini fanous -->
        <line x1="124" y1="82" x2="124" y2="96" stroke="#FACC15" stroke-width="1.5"/>
        <circle cx="124" cy="112" r="20" fill="url(#${p}Glow)" class="fs-ram-lantern-glow"/>
        <path d="M117 99 L131 99 L129 119 L119 119 Z" fill="url(#${p}Gold)" stroke="#9E7300" stroke-width="1"/>
        <path d="M118 99 C120 93, 128 93, 130 99 Z" fill="#9E7300"/>
        <path d="M116 119 L132 119 L133 123 L115 123 Z" fill="#9E7300"/>
        <!-- Left arm waving warmly -->
        <path d="M46 110 C32 112, 24 102, 26 92" stroke="url(#${p}Robe)" stroke-width="14" stroke-linecap="round"/>
        <circle cx="26" cy="90" r="6" fill="url(#${p}Skin)"/>
        <!-- Head -->
        <circle cx="75" cy="68" r="23" fill="url(#${p}Skin)"/>
        <!-- Friendly eyes & eyebrows -->
        <circle cx="67" cy="66" r="2.7" fill="#0B1B3A"/>
        <circle cx="83" cy="66" r="2.7" fill="#0B1B3A"/>
        <circle cx="68" cy="65" r="0.9" fill="#FFFFFF"/>
        <circle cx="84" cy="65" r="0.9" fill="#FFFFFF"/>
        <path d="M62 60 Q67 57 71 60" stroke="#472D1C" stroke-width="1.6" fill="none" stroke-linecap="round"/>
        <path d="M79 60 Q83 57 88 60" stroke="#472D1C" stroke-width="1.6" fill="none" stroke-linecap="round"/>
        <!-- Warm rosy cheeks & joyful smile -->
        <circle cx="61" cy="72" r="3.5" fill="#F29F8F" opacity="0.5"/>
        <circle cx="89" cy="72" r="3.5" fill="#F29F8F" opacity="0.5"/>
        <path d="M68 74 Q75 81 82 74" stroke="#7C3F2C" stroke-width="2" fill="none" stroke-linecap="round"/>
        <!-- Traditional Taqiyah cap (emerald + gold pattern) -->
        <path d="M52 60 C52 44, 62 39, 75 39 C88 39, 98 44, 98 60 Z" fill="url(#${p}Robe)" stroke="#FACC15" stroke-width="1.4"/>
        <path d="M54 55 L96 55" stroke="#FACC15" stroke-width="2" stroke-dasharray="3 3"/>
        <circle cx="75" cy="48" r="3" fill="#FACC15"/>
      </svg>`;
  }

  // Cluster of Hanging Lanterns for banners & login header
  function lanternsClusterSvg(className) {
    return `
      <svg class="${className || ''}" viewBox="0 0 130 110" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        ${fanousSvg(26, 0, 0.92, '#FACC15', '#B48100')}
        ${fanousSvg(66, 0, 1.32, '#FEF08A', '#9E7300')}
        ${fanousSvg(106, 0, 0.85, '#34D399', '#0B4F3F')}
        <path class="fs-ram-star-dot" d="M45 64 L46.6 67.5 L50.5 67.8 L47.5 70.3 L48.4 74 L45 72 L41.6 74 L42.5 70.3 L39.5 67.8 L43.4 67.5 Z" fill="#FEF08A"/>
        <circle class="fs-ram-star-dot" cx="88" cy="56" r="2" fill="#FACC15"/>
      </svg>`;
  }

  // Tiny delicate Crescent & Star ornament for department cards
  function cardCrescentSvg() {
    return `
      <svg class="fs-ram-card-ornament" viewBox="0 0 36 36" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <path d="M23 7 C15 7, 9 13, 9 21 C9 27, 13 31, 19 32 C14 29, 12 23, 14 17 C16 12, 20 9, 26 9 C25 8, 24 7, 23 7 Z" fill="#D4A100"/>
        <path d="M25 13 L26.2 15.8 L29.2 16 L26.9 18 L27.6 21 L25 19.4 L22.4 21 L23.1 18 L20.8 16 L23.8 15.8 Z" fill="#0B4F3F"/>
      </svg>`;
  }

  // 1. Mount Hanging Ramadan Lanterns Garland at top of viewport
  function mountGarlandBar() {
    if (document.querySelector('.fs-ram-garland-bar')) return;

    const bar = document.createElement('div');
    bar.className = 'fs-ram-garland-bar';
    bar.setAttribute('aria-hidden', 'true');

    const isMobile = window.innerWidth <= 768;
    const width = isMobile ? 420 : 1440;
    const count = isMobile ? 5 : 13;
    const step = width / count;

    let wireD = `M 0 4`;
    let items = '';
    for (let i = 0; i < count; i++) {
      const x1 = i * step;
      const x2 = x1 + step;
      const mid = (x1 + x2) / 2;
      wireD += ` Q ${mid.toFixed(1)} 16 ${x2.toFixed(1)} 4`;

      // Alternating glowing gold & emerald lanterns + tiny stars
      if (i % 2 === 0) {
        const isEmerald = (i / 2) % 3 === 1;
        items += fanousSvg(mid, 9, isMobile ? 0.62 : 0.78, isEmerald ? '#6EE7B7' : '#FEF08A', isEmerald ? '#0B4F3F' : '#B48100');
      } else {
        items += `
          <g class="fs-ram-star-dot" transform="translate(${mid.toFixed(1)}, 14)">
            <line x1="0" y1="-5" x2="0" y2="3" stroke="#D4A100" stroke-width="1"/>
            <path d="M0 2 L2 7 L7 7.5 L3 10.8 L4.2 16 L0 13.2 L-4.2 16 L-3 10.8 L-7 7.5 L-2 7 Z" fill="#FACC15"/>
          </g>`;
      }
    }

    bar.innerHTML = `
      <svg class="fs-ram-garland-svg" viewBox="0 0 ${width} 58" preserveAspectRatio="xMidYMin slice" xmlns="http://www.w3.org/2000/svg">
        <path d="${wireD}" stroke="#D4A100" stroke-width="1.6" fill="none" opacity="0.72"/>
        ${items}
      </svg>`;

    document.body.appendChild(bar);
  }

  // 2. Mount Subtle Twinkling Ambient Stars
  function mountAmbientStars() {
    if (document.querySelector('.fs-ram-ambient-layer')) return;
    if (localStorage.getItem(PREF_KEY) === '1') {
      document.body.classList.add('fs-ram-decor-paused');
    }

    const layer = document.createElement('div');
    layer.className = 'fs-ram-ambient-layer';
    layer.setAttribute('aria-hidden', 'true');

    const isMobile = window.innerWidth <= 768;
    const count = isMobile ? 10 : 18;
    const glyphs = ['✦', '✧', '⋆', '·'];

    for (let i = 0; i < count; i++) {
      const s = document.createElement('span');
      const tint = i % 5 === 0 ? ' is-silver' : (i % 7 === 0 ? ' is-emerald' : '');
      s.className = `fs-ram-ambient-star${tint}`;
      s.textContent = glyphs[i % glyphs.length];

      const left = ((i * 29.7 + 7) % 94).toFixed(2);
      const top = ((i * 37.1 + 8) % 92).toFixed(2);
      const size = (10 + (i % 4) * 4).toFixed(0);
      const dur = (3.4 + (i % 5) * 0.9).toFixed(1);
      const delay = (-((i * 1.1) % 6)).toFixed(1);
      const op = (0.22 + (i % 4) * 0.1).toFixed(2);

      s.style.left = `${left}%`;
      s.style.top = `${top}%`;
      s.style.fontSize = `${size}px`;
      s.style.setProperty('--star-dur', `${dur}s`);
      s.style.setProperty('--star-delay', `${delay}s`);
      s.style.setProperty('--star-opacity', op);
      layer.appendChild(s);
    }

    document.body.appendChild(layer);
  }

  // 3. Decorate Main Dashboard Hero with Ramadan Greeting, Crescent, Lanterns & Character
  function decorateHubHero() {
    const hero = document.querySelector('.fs-hub-hero');
    if (!hero || hero.querySelector('.fs-ram-hero-decor')) return;

    const decor = document.createElement('div');
    decor.className = 'fs-ram-hero-decor';
    decor.setAttribute('aria-hidden', 'true');
    decor.innerHTML = `
      ${crescentMoonSvg('fs-ram-hero-crescent')}
      ${lanternsClusterSvg('fs-ram-hero-lanterns-right')}
      ${ramadanCharacterSvg('fs-ram-hero-character')}
    `;
    hero.insertBefore(decor, hero.firstChild);

    // Insert elegant Ramadan greeting banner near top of hero content
    const heroContent = hero.querySelector('.fs-hub-hero-content') || hero;
    if (!hero.querySelector('.fs-ram-greeting-box')) {
      const box = document.createElement('div');
      box.className = 'fs-ram-greeting-box';
      box.innerHTML = `
        <div class="fs-ram-greeting-title">رمضان كريم 🌙</div>
        <div class="fs-ram-greeting-sub">كل عام وأنتم بخير، أعاده الله علينا وعليكم بالخير واليمن والبركات.</div>
      `;
      heroContent.insertBefore(box, heroContent.firstChild);
    }

    // Decoration toggle button inside hero strip
    const strip = hero.querySelector('.fs-hub-hero-strip');
    if (strip && !strip.querySelector('.fs-ram-decor-toggle')) {
      const toggle = document.createElement('button');
      toggle.type = 'button';
      toggle.className = 'fs-ram-decor-toggle';
      toggle.id = 'fs-ram-decor-toggle-btn';
      const syncLabel = () => {
        const paused = document.body.classList.contains('fs-ram-decor-paused');
        toggle.textContent = paused ? '🌙 تشغيل الزخارف' : '🌙 إيقاف الزخارف';
      };
      syncLabel();
      toggle.addEventListener('click', () => {
        const paused = document.body.classList.toggle('fs-ram-decor-paused');
        try { localStorage.setItem(PREF_KEY, paused ? '1' : '0'); } catch { }
        syncLabel();
      });
      strip.appendChild(toggle);
    }
  }

  // 4. Decorate Login Card Header with Ramadan Greeting, Lanterns & Character
  function decorateLogin() {
    const head = document.querySelector('.auth-modal-header');
    if (!head || head.querySelector('.auth-ram-character-wrap')) return;

    const charWrap = document.createElement('div');
    charWrap.className = 'auth-ram-character-wrap';
    charWrap.setAttribute('aria-hidden', 'true');
    charWrap.innerHTML = ramadanCharacterSvg();
    head.appendChild(charWrap);

    const lanWrap = document.createElement('div');
    lanWrap.className = 'auth-ram-lanterns-wrap';
    lanWrap.setAttribute('aria-hidden', 'true');
    lanWrap.innerHTML = lanternsClusterSvg();
    head.appendChild(lanWrap);

    if (!head.querySelector('.auth-ram-greeting-pill')) {
      const pill = document.createElement('div');
      pill.className = 'auth-ram-greeting-pill';
      pill.innerHTML = `
        <span>رمضان كريم 🌙</span>
        <small>كل عام وأنتم بخير، أعاده الله علينا وعليكم بالخير واليمن والبركات.</small>
      `;
      head.appendChild(pill);
    }
  }

  // 5. Delicate Crescent & Star Corner Accent on All Department Cards
  function decorateDepartmentCards() {
    document.querySelectorAll('#dept-cards-grid .dept-card').forEach((card) => {
      if (card.querySelector('.fs-ram-card-ornament')) return;
      card.insertAdjacentHTML('afterbegin', cardCrescentSvg());
    });
  }

  // 6. Subtle Hanging Lanterns on Internal Department Hero Banners
  function decorateDepartmentBanners() {
    const selectors = [
      '.qoc-shipment-banner',
      '.finance-mgmt-title-card',
      '.storage-hero-banner',
      '.coord-hero-card'
    ];
    selectors.forEach((sel) => {
      document.querySelectorAll(sel).forEach((el) => {
        if (el.querySelector('.fs-ram-banner-ornament')) return;
        const wrap = document.createElement('div');
        wrap.className = 'fs-ram-banner-ornament';
        wrap.setAttribute('aria-hidden', 'true');
        wrap.innerHTML = lanternsClusterSvg();
        el.appendChild(wrap);
      });
    });
  }

  function applyAllDecorations() {
    mountGarlandBar();
    mountAmbientStars();
    decorateHubHero();
    decorateLogin();
    decorateDepartmentCards();
    decorateDepartmentBanners();
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', applyAllDecorations);
  } else {
    applyAllDecorations();
  }

  document.addEventListener('chat:view:changed', () => {
    setTimeout(decorateDepartmentBanners, 250);
  });
})();
