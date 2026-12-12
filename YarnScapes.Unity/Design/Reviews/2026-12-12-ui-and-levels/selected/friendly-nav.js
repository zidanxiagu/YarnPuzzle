"use strict";

const friendlyNavDrawings = {
  library: `
    <g transform="rotate(-9 14 15)">
      <rect x="2.8" y="5.1" width="20.8" height="18" rx="2.8" fill="#b5ccdf"/>
    </g>
    <rect x="6.3" y="8.4" width="23.2" height="19.2" rx="3" fill="#fffcf0"/>
    <rect x="9.1" y="11.2" width="17.6" height="12.4" rx="1.5" fill="#bddfe9" stroke="none"/>
    <circle cx="21.5" cy="14.5" r="2" fill="#edaa53" stroke="none"/>
    <path d="M9.2 21l4.7-4.7 3.5 3.4 2.8-2.5 6.4 5.1v1.3H9.2z" fill="#78ad86" stroke="none"/>
    <path d="m10.3 20.1 3.6-3.7 3.7 3.6" fill="none" stroke-width="1.45"/>
    <path d="M10.6 25.4h4.5" fill="none" stroke="#a2afa7" stroke-width="1.05"/>`,
  daily: `
    <path d="M6.6 6.5h19.2l3.5 19c.2 1.1-.6 1.9-1.6 1.9H9.6z" fill="#e8b485"/>
    <rect x="3.6" y="6.6" width="23.1" height="20.5" rx="3" fill="#fffaf0"/>
    <path d="M3.6 12.3V9.7a3 3 0 0 1 3-3h17.1a3 3 0 0 1 3 3v2.6z" fill="#e9a27d"/>
    <path d="M9.1 4v4.6m11.9-4.6v4.6" fill="none" stroke-width="2.5"/>
    <path d="M8.1 16.2h2m-2 4.3h2" fill="none" stroke="#b4bfaf" stroke-width="2"/>
    <path d="M18.4 15.4c1.3-1 3.3-.4 3.8 1.1.8 2.4-2.2 4.7-4.2 5.9-1.6-1-5-3.9-4.3-6 .6-1.7 2.9-2 4.1-.7l.3.3z" fill="#d89272" stroke="none"/>`,
  collection: `
    <path d="M5.6 7.3a3 3 0 0 1 3-3h15.9a2.3 2.3 0 0 1 2.3 2.3v18.1H8.5a2.9 2.9 0 0 1-2.9-2.9z" fill="#a4c5b3"/>
    <path d="M5 8.9a2.5 2.5 0 0 1 2.5-2.5h15.6a2 2 0 0 1 2 2v18.5H8.1A3.1 3.1 0 0 1 5 23.8z" fill="#cee0d2"/>
    <path d="M8 23.2h17.1v4.7H8a2.4 2.4 0 1 1 0-4.7z" fill="#fff9e9"/>
    <path d="M9.5 7v15.8" fill="none" stroke="#759685" stroke-width="1.25"/>
    <rect x="12.6" y="11" width="9.3" height="7.1" rx="1.6" fill="#f8f6e9" stroke-width="1.05"/>
    <path d="m15 14.7 1.6 1.4 2.9-3" fill="none" stroke-width="1.35"/>
    <path d="M17 23.6h4.1v6l-2-1.3-2.1 1.3z" fill="#e9aa70" stroke-width="1.3"/>`,
};

function friendlyNavIcon(id) {
  return `<svg class="nav-art" viewBox="-9 0 50 32" aria-hidden="true" focusable="false">
    <rect class="nav-art-halo" x="-8.5" y="0.5" width="49" height="31" rx="15.5"/>
    <g stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round">
      ${friendlyNavDrawings[id]}
    </g>
  </svg>`;
}
