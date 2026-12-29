/* ==========================================================================
   FACESTONE CHRISTMAS DECORATIONS MODULE
   Pure crisp SVG art & lightweight CSS-animated snowfall.
   • Zero impact on business logic, APIs, permissions, or DOM form structure
   • 100% pointer-events: none on every decorative layer
   • Hidden cleanly during @media print and respects prefers-reduced-motion
   ========================================================================== */
(function () {
  'use strict';

  if (window.__fsChristmasInitialized) return;
  window.__fsChristmasInitialized = true;

  const SNOW_PREF_KEY = 'facestone_xmas_snow_paused';

  let svgUid = 0;
  function nextUid(prefix) {
    svgUid += 1;
    return `${prefix}_${svgUid}`;
  }

  // Crisp studio-crafted SVG Santa Claus illustration (unique gradient IDs per instance)
  function santaSvg(className) {
    const p = nextUid('fsSanta');
    return `
      <svg class="${className || ''}" viewBox="0 0 180 190" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <linearGradient id="${p}Coat" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stop-color="#DC2626"/>
            <stop offset="60%" stop-color="#B91C1C"/>
            <stop offset="100%" stop-color="#7F1D1D"/>
          </linearGradient>
          <linearGradient id="${p}Gold" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stop-color="#FEF08A"/>
            <stop offset="50%" stop-color="#F5C400"/>
            <stop offset="100%" stop-color="#B48100"/>
          </linearGradient>
          <radialGradient id="${p}Skin" cx="50%" cy="40%" r="55%">
            <stop offset="0%" stop-color="#FDE3CF"/>
            <stop offset="100%" stop-color="#F5BFA0"/>
          </radialGradient>
          <radialGradient id="${p}Orb" cx="35%" cy="30%" r="65%">
            <stop offset="0%" stop-color="#FEF9C3"/>
            <stop offset="50%" stop-color="#FACC15"/>
            <stop offset="100%" stop-color="#B48100"/>
          </radialGradient>
        </defs>
        <!-- Soft base shadow -->
        <ellipse cx="90" cy="182" rx="58" ry="7" fill="rgba(0,0,0,0.28)"/>
        <!-- Body / Red velvet coat -->
        <path d="M40 180 C40 132, 54 106, 90 106 C126 106, 140 132, 140 180 Z" fill="url(#${p}Coat)"/>
        <!-- Center white fur trim -->
        <rect x="82" y="108" width="16" height="72" rx="8" fill="#F8FAFC"/>
        <!-- Bottom coat trim -->
        <rect x="34" y="168" width="112" height="14" rx="7" fill="#F8FAFC"/>
        <!-- Belt -->
        <rect x="44" y="140" width="92" height="14" rx="5" fill="#0B1F19"/>
        <!-- Gold buckle -->
        <rect x="78" y="137" width="24" height="20" rx="4" fill="url(#${p}Gold)"/>
        <rect x="84" y="143" width="12" height="8" rx="2" fill="#0B1F19"/>
        <!-- Raised arm holding golden ornament -->
        <path d="M126 122 C146 116, 156 102, 156 90" stroke="url(#${p}Coat)" stroke-width="20" stroke-linecap="round"/>
        <circle cx="156" cy="88" r="9" fill="#F8FAFC"/>
        <circle cx="156" cy="83" r="6" fill="url(#${p}Skin)"/>
        <line x1="156" y1="88" x2="156" y2="104" stroke="#F5C400" stroke-width="2"/>
        <circle cx="156" cy="113" r="11" fill="url(#${p}Orb)"/>
        <ellipse cx="152" cy="109" rx="3.5" ry="2.2" fill="rgba(255,255,255,0.65)" transform="rotate(-25 152 109)"/>
        <!-- Left arm resting -->
        <path d="M52 124 C36 130, 30 146, 36 156" stroke="url(#${p}Coat)" stroke-width="19" stroke-linecap="round"/>
        <circle cx="37" cy="156" r="8.5" fill="#F8FAFC"/>
        <!-- Head -->
        <circle cx="90" cy="76" r="28" fill="url(#${p}Skin)"/>
        <!-- Fluffy Beard -->
        <path d="M62 78 C58 102, 70 124, 90 126 C110 124, 122 102, 118 78 C111 86, 100 90, 90 90 C80 90, 69 86, 62 78 Z" fill="#FFFFFF"/>
        <path d="M66 96 C70 112, 80 120, 90 120 C100 120, 110 112, 114 96" stroke="#E2E8F0" stroke-width="2" fill="none" stroke-linecap="round"/>
        <!-- Mustache -->
        <path d="M90 82 C83 78, 72 80, 69 87 C76 89, 85 87, 90 84 C95 87, 104 89, 111 87 C108 80, 97 78, 90 82 Z" fill="#F8FAFC" stroke="#E2E8F0" stroke-width="0.8"/>
        <!-- Rosy cheeks & smile -->
        <circle cx="74" cy="76" r="5" fill="#FCA5A5" opacity="0.65"/>
        <circle cx="106" cy="76" r="5" fill="#FCA5A5" opacity="0.65"/>
        <ellipse cx="90" cy="79" rx="5.5" ry="4.5" fill="#E89382"/>
        <!-- Eyes & gold spectacles -->
        <circle cx="79" cy="69" r="3" fill="#0F172A"/>
        <circle cx="101" cy="69" r="3" fill="#0F172A"/>
        <circle cx="80" cy="68" r="1" fill="#FFFFFF"/>
        <circle cx="102" cy="68" r="1" fill="#FFFFFF"/>
        <circle cx="79" cy="69" r="7" stroke="#F5C400" stroke-width="1.6" fill="none"/>
        <circle cx="101" cy="69" r="7" stroke="#F5C400" stroke-width="1.6" fill="none"/>
        <line x1="86" y1="69" x2="94" y2="69" stroke="#F5C400" stroke-width="1.6"/>
        <!-- Santa Hat -->
        <path d="M58 58 C62 28, 92 14, 126 24 C138 28, 144 40, 140 50 C134 40, 122 36, 112 42 C108 45, 112 50, 118 54 L60 58 Z" fill="url(#${p}Coat)"/>
        <rect x="56" y="51" width="68" height="14" rx="7" fill="#FFFFFF"/>
        <circle cx="142" cy="48" r="9.5" fill="#FFFFFF"/>
      </svg>`;
  }

  // Crisp studio-crafted SVG Luxury Christmas Tree (unique gradient IDs per instance)
  function treeSvg(className) {
    const p = nextUid('fsTree');
    return `
      <svg class="${className || ''}" viewBox="0 0 150 190" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <linearGradient id="${p}G1" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stop-color="#1E8A63"/>
            <stop offset="100%" stop-color="#0B4A35"/>
          </linearGradient>
          <linearGradient id="${p}G2" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stop-color="#197855"/>
            <stop offset="100%" stop-color="#083B2A"/>
          </linearGradient>
          <linearGradient id="${p}Gold" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stop-color="#FEF08A"/>
            <stop offset="55%" stop-color="#F5C400"/>
            <stop offset="100%" stop-color="#B48100"/>
          </linearGradient>
        </defs>
        <ellipse cx="75" cy="182" rx="46" ry="6" fill="rgba(0,0,0,0.28)"/>
        <!-- Trunk -->
        <rect x="65" y="156" width="20" height="26" rx="3" fill="#5C3A21"/>
        <!-- Pine Tiers -->
        <path d="M75 88 L18 162 Q75 170 132 162 Z" fill="url(#${p}G2)"/>
        <path d="M75 56 L28 122 Q75 130 122 122 Z" fill="url(#${p}G1)"/>
        <path d="M75 26 L42 82 Q75 88 108 82 Z" fill="url(#${p}G1)"/>
        <!-- Gold Garland Curves -->
        <path d="M47 72 Q75 86 103 70" stroke="#FACC15" stroke-width="2.2" fill="none" stroke-linecap="round" opacity="0.9"/>
        <path d="M35 112 Q75 130 116 108" stroke="#FACC15" stroke-width="2.4" fill="none" stroke-linecap="round" opacity="0.9"/>
        <path d="M25 148 Q75 168 126 146" stroke="#FACC15" stroke-width="2.5" fill="none" stroke-linecap="round" opacity="0.9"/>
        <!-- Ornaments -->
        <circle cx="62" cy="64" r="5.5" fill="#DC2626"/><circle cx="60" cy="62" r="1.6" fill="rgba(255,255,255,0.65)"/>
        <circle cx="90" cy="70" r="5" fill="#FDE047"/><circle cx="88.5" cy="68.5" r="1.4" fill="#FFFFFF"/>
        <circle cx="52" cy="104" r="6" fill="#E2E8F0"/><circle cx="50" cy="102" r="1.8" fill="#FFFFFF"/>
        <circle cx="78" cy="96" r="6.5" fill="#DC2626"/><circle cx="76" cy="94" r="2" fill="rgba(255,255,255,0.65)"/>
        <circle cx="102" cy="108" r="5.5" fill="#FACC15"/>
        <circle cx="42" cy="142" r="7" fill="#DC2626"/><circle cx="40" cy="140" r="2" fill="rgba(255,255,255,0.65)"/>
        <circle cx="68" cy="134" r="6" fill="#FACC15"/>
        <circle cx="94" cy="148" r="6.5" fill="#E2E8F0"/>
        <circle cx="114" cy="138" r="6" fill="#DC2626"/>
        <!-- Glowing Fairy Bulbs -->
        <circle cx="70" cy="50" r="2.2" fill="#FEF9C3" class="fs-xmas-bulb-a"/>
        <circle cx="82" cy="84" r="2.4" fill="#FCA5A5" class="fs-xmas-bulb-b"/>
        <circle cx="59" cy="122" r="2.5" fill="#FEF08A" class="fs-xmas-bulb-c"/>
        <circle cx="86" cy="122" r="2.4" fill="#E0F2FE" class="fs-xmas-bulb-d"/>
        <circle cx="54" cy="154" r="2.5" fill="#FEF08A" class="fs-xmas-bulb-b"/>
        <circle cx="104" cy="152" r="2.4" fill="#FCA5A5" class="fs-xmas-bulb-a"/>
        <!-- Gift Boxes -->
        <rect x="30" y="164" width="24" height="18" rx="2" fill="#B91C1C"/>
        <rect x="40" y="164" width="4" height="18" fill="#FACC15"/>
        <rect x="30" y="171" width="24" height="3.5" fill="#FACC15"/>
        <rect x="96" y="162" width="28" height="20" rx="2" fill="#F5C400"/>
        <rect x="108" y="162" width="4" height="20" fill="#991B1B"/>
        <rect x="96" y="170" width="28" height="3.5" fill="#991B1B"/>
        <!-- Star Topper -->
        <polygon points="75,6 80,19 94,19 82,27 86,40 75,32 64,40 68,27 56,19 70,19" fill="url(#${p}Gold)" class="fs-xmas-bulb-a"/>
      </svg>`;
  }

  // Hanging Ornaments Cluster (unique gradient IDs per instance)
  function ornamentsClusterSvg(className) {
    const p = nextUid('fsOrb');
    return `
      <svg class="${className || ''}" viewBox="0 0 120 112" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <radialGradient id="${p}Red" cx="35%" cy="30%" r="65%">
            <stop offset="0%" stop-color="#F87171"/>
            <stop offset="50%" stop-color="#B91C1C"/>
            <stop offset="100%" stop-color="#7F1D1D"/>
          </radialGradient>
          <radialGradient id="${p}Gold" cx="35%" cy="30%" r="65%">
            <stop offset="0%" stop-color="#FEF9C3"/>
            <stop offset="50%" stop-color="#F5C400"/>
            <stop offset="100%" stop-color="#9A6B00"/>
          </radialGradient>
          <radialGradient id="${p}Silver" cx="35%" cy="30%" r="65%">
            <stop offset="0%" stop-color="#FFFFFF"/>
            <stop offset="55%" stop-color="#CBD5E1"/>
            <stop offset="100%" stop-color="#64748B"/>
          </radialGradient>
        </defs>
        <!-- Left Red Ornament -->
        <g class="fs-xmas-sway-a">
          <line x1="26" y1="0" x2="26" y2="48" stroke="#FACC15" stroke-width="1.5"/>
          <rect x="21" y="45" width="10" height="6" rx="2" fill="#F5C400"/>
          <circle cx="26" cy="68" r="19" fill="url(#${p}Red)"/>
          <path d="M9 68 Q26 78 43 68" stroke="rgba(254,240,138,0.65)" stroke-width="2" fill="none"/>
          <ellipse cx="19" cy="60" rx="5" ry="3.2" fill="rgba(255,255,255,0.48)" transform="rotate(-28 19 60)"/>
        </g>
        <!-- Center Gold Ornament -->
        <g class="fs-xmas-sway-b">
          <line x1="64" y1="0" x2="64" y2="30" stroke="#FDE047" stroke-width="1.5"/>
          <rect x="59" y="28" width="10" height="5" rx="2" fill="#D4A100"/>
          <circle cx="64" cy="48" r="16" fill="url(#${p}Gold)"/>
          <ellipse cx="58" cy="41" rx="4.2" ry="2.6" fill="rgba(255,255,255,0.58)" transform="rotate(-28 58 41)"/>
        </g>
        <!-- Right Silver Ornament -->
        <g class="fs-xmas-sway-a">
          <line x1="96" y1="0" x2="96" y2="62" stroke="#E2E8F0" stroke-width="1.4"/>
          <rect x="92" y="59" width="8" height="5" rx="1.8" fill="#F5C400"/>
          <circle cx="96" cy="77" r="14" fill="url(#${p}Silver)"/>
          <ellipse cx="91" cy="71" rx="3.8" ry="2.2" fill="rgba(255,255,255,0.7)" transform="rotate(-28 91 71)"/>
        </g>
      </svg>`;
  }

  // Minimal Holly Sprig for department card corners
  function hollySvg() {
    return `
      <svg class="fs-xmas-card-holly" viewBox="0 0 32 24" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <path d="M16 12 C11 5, 4 6, 2 11 C6 12, 7 16, 13 15 Z" fill="#14533F"/>
        <path d="M16 12 C21 5, 28 6, 30 11 C26 12, 25 16, 19 15 Z" fill="#0B3D2E"/>
        <circle cx="16" cy="12" r="3" fill="#DC2626"/>
        <circle cx="13.2" cy="15.2" r="2.6" fill="#B91C1C"/>
        <circle cx="18.8" cy="15.2" r="2.6" fill="#DC2626"/>
        <circle cx="15" cy="11" r="0.9" fill="#FCA5A5"/>
      </svg>`;
  }

  // 1. Mount Global Hanging Christmas Lights Garland
  function mountLightsBar() {
    if (document.querySelector('.fs-xmas-lights-bar')) return;
    const bar = document.createElement('div');
    bar.className = 'fs-xmas-lights-bar';
    bar.setAttribute('aria-hidden', 'true');

    const width = 1440;
    const colors = [
      { fill: '#EF4444', glow: 'rgba(239,68,68,0.85)', cls: 'fs-xmas-bulb-a' },
      { fill: '#FACC15', glow: 'rgba(250,204,21,0.9)', cls: 'fs-xmas-bulb-b' },
      { fill: '#10B981', glow: 'rgba(16,185,129,0.85)', cls: 'fs-xmas-bulb-c' },
      { fill: '#E0F2FE', glow: 'rgba(224,242,254,0.9)', cls: 'fs-xmas-bulb-d' },
      { fill: '#FDE047', glow: 'rgba(253,224,71,0.85)', cls: 'fs-xmas-bulb-a' }
    ];

    const segCount = 6;
    const segW = width / segCount;
    let wireD = `M 0 5`;
    let bulbsHtml = '';
    let idx = 0;

    for (let s = 0; s < segCount; s++) {
      const x0 = s * segW;
      const xMid = x0 + segW / 2;
      const x1 = x0 + segW;
      wireD += ` Q ${xMid} 24, ${x1} 5`;

      for (let b = 1; b <= 5; b++) {
        const t = b / 6;
        const bx = (1 - t) * (1 - t) * x0 + 2 * (1 - t) * t * xMid + t * t * x1;
        const by = (1 - t) * (1 - t) * 5 + 2 * (1 - t) * t * 24 + t * t * 5;
        const col = colors[idx % colors.length];
        idx++;
        bulbsHtml += `
          <g class="fs-xmas-bulb ${col.cls}">
            <rect x="${(bx - 2.2).toFixed(1)}" y="${(by - 0.5).toFixed(1)}" width="4.4" height="4.2" rx="1" fill="#0B3D2E"/>
            <circle cx="${bx.toFixed(1)}" cy="${(by + 7.5).toFixed(1)}" r="7" fill="${col.glow}" opacity="0.34"/>
            <ellipse cx="${bx.toFixed(1)}" cy="${(by + 7.2).toFixed(1)}" rx="3.8" ry="5" fill="${col.fill}"/>
            <ellipse cx="${(bx - 1.1).toFixed(1)}" cy="${(by + 5.8).toFixed(1)}" rx="1.1" ry="1.8" fill="rgba(255,255,255,0.75)"/>
          </g>`;
      }
    }

    bar.innerHTML = `
      <svg class="fs-xmas-lights-svg" viewBox="0 0 ${width} 36" preserveAspectRatio="xMidYMin slice" xmlns="http://www.w3.org/2000/svg">
        <path d="${wireD}" stroke="#062119" stroke-width="2.2" fill="none"/>
        <path d="${wireD}" stroke="rgba(245,196,0,0.28)" stroke-width="0.9" fill="none"/>
        ${bulbsHtml}
      </svg>`;

    document.body.appendChild(bar);
  }

  // 2. Mount Subtle Falling Snowflakes
  function mountSnowLayer() {
    if (document.querySelector('.fs-xmas-snow-layer')) return;
    if (localStorage.getItem(SNOW_PREF_KEY) === '1') {
      document.body.classList.add('fs-xmas-snow-paused');
    }

    const layer = document.createElement('div');
    layer.className = 'fs-xmas-snow-layer';
    layer.setAttribute('aria-hidden', 'true');

    const isMobile = window.innerWidth <= 768;
    const count = isMobile ? 12 : 22;
    const glyphs = ['❄', '❅', '✦'];

    for (let i = 0; i < count; i++) {
      const f = document.createElement('span');
      const useDot = i % 3 === 0;
      const tint = i % 7 === 0 ? ' is-gold' : (i % 4 === 0 ? ' is-silver' : '');
      f.className = `fs-xmas-flake${useDot ? ' is-dot' : ''}${tint}`;

      const leftPct = ((i * 37.3 + 5) % 97).toFixed(2);
      const sizePx = useDot ? (4 + (i % 4) * 1.4) : (10 + (i % 4) * 3.5);
      const dur = (11 + (i % 7) * 2.3).toFixed(1);
      const delay = (-((i * 1.7) % 14)).toFixed(1);
      const drift = (i % 2 === 0 ? 1 : -1) * (18 + (i % 5) * 9);
      const op = (0.42 + (i % 4) * 0.14).toFixed(2);

      f.style.left = `${leftPct}%`;
      f.style.animationDuration = `${dur}s`;
      f.style.animationDelay = `${delay}s`;
      f.style.setProperty('--flake-drift', `${drift}px`);
      f.style.setProperty('--flake-opacity', op);

      if (useDot) {
        f.style.width = `${sizePx}px`;
        f.style.height = `${sizePx}px`;
      } else {
        f.textContent = glyphs[i % glyphs.length];
        f.style.fontSize = `${sizePx}px`;
        f.style.lineHeight = '1';
      }
      layer.appendChild(f);
    }

    document.body.appendChild(layer);
  }

  // 3. Decorate Hub Hero Banner (Santa + Tree + Hanging Ornaments + Snow Toggle)
  function decorateHubHero() {
    const hero = document.querySelector('.fs-hub-hero');
    if (!hero || hero.querySelector('.fs-xmas-hero-decor')) return;

    const decor = document.createElement('div');
    decor.className = 'fs-xmas-hero-decor';
    decor.setAttribute('aria-hidden', 'true');
    decor.innerHTML = `
      ${ornamentsClusterSvg('fs-xmas-hero-ornaments-right')}
      ${ornamentsClusterSvg('fs-xmas-hero-ornaments-left')}
      ${treeSvg('fs-xmas-hero-tree')}
      ${santaSvg('fs-xmas-hero-santa')}
    `;
    hero.insertBefore(decor, hero.firstChild);

    // Subtle holiday badge & snow toggle inside existing hero strip
    const strip = hero.querySelector('.fs-hub-hero-strip');
    if (strip && !strip.querySelector('.fs-xmas-hero-badge')) {
      const badge = document.createElement('span');
      badge.className = 'fs-hub-stat-chip fs-xmas-hero-badge';
      badge.innerHTML = '🎄 Merry Christmas • كل عام وأنتم بخير';
      strip.appendChild(badge);

      const toggle = document.createElement('button');
      toggle.type = 'button';
      toggle.className = 'fs-xmas-snow-toggle';
      toggle.id = 'fs-xmas-snow-toggle-btn';
      const updateLabel = () => {
        const paused = document.body.classList.contains('fs-xmas-snow-paused');
        toggle.textContent = paused ? '❄ تشغيل الثلوج' : '❄ إيقاف الثلوج';
      };
      updateLabel();
      toggle.addEventListener('click', () => {
        const paused = document.body.classList.toggle('fs-xmas-snow-paused');
        try { localStorage.setItem(SNOW_PREF_KEY, paused ? '1' : '0'); } catch { }
        updateLabel();
      });
      strip.appendChild(toggle);
    }
  }

  // 4. Decorate Login Card Header with Santa & Ornaments
  function decorateLogin() {
    const head = document.querySelector('.auth-modal-header');
    if (!head || head.querySelector('.auth-xmas-santa-wrap')) return;

    const santaWrap = document.createElement('div');
    santaWrap.className = 'auth-xmas-santa-wrap';
    santaWrap.setAttribute('aria-hidden', 'true');
    santaWrap.innerHTML = santaSvg();
    head.appendChild(santaWrap);

    const orbWrap = document.createElement('div');
    orbWrap.className = 'auth-xmas-ornaments-wrap';
    orbWrap.setAttribute('aria-hidden', 'true');
    orbWrap.innerHTML = ornamentsClusterSvg();
    head.appendChild(orbWrap);

    if (!head.querySelector('.auth-xmas-subtitle-pill')) {
      const pill = document.createElement('div');
      pill.className = 'auth-xmas-subtitle-pill';
      pill.textContent = '🎄 Happy Holidays from FaceStone';
      head.appendChild(pill);
    }
  }

  // 5. Add Delicate Holly Accents to All 11 Department Cards
  function decorateDepartmentCards() {
    document.querySelectorAll('#dept-cards-grid .dept-card').forEach((card) => {
      if (card.querySelector('.fs-xmas-card-holly')) return;
      card.insertAdjacentHTML('afterbegin', hollySvg());
    });
  }

  // 6. Add Subtle Corner Ornaments to Internal Department Hero Banners
  function decorateDepartmentBanners() {
    const selectors = [
      '.qoc-shipment-banner',
      '.finance-mgmt-title-card',
      '.storage-hero-banner'
    ];
    selectors.forEach((sel) => {
      document.querySelectorAll(sel).forEach((el) => {
        if (el.querySelector('.fs-xmas-banner-ornament')) return;
        const wrap = document.createElement('div');
        wrap.className = 'fs-xmas-banner-ornament';
        wrap.setAttribute('aria-hidden', 'true');
        wrap.innerHTML = ornamentsClusterSvg();
        el.appendChild(wrap);
      });
    });
  }

  function applyAllDecorations() {
    mountLightsBar();
    mountSnowLayer();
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

  // Re-check dynamic banners (like Lab Final Product Tests rendered dynamically)
  document.addEventListener('chat:view:changed', () => {
    setTimeout(decorateDepartmentBanners, 250);
  });
})();
