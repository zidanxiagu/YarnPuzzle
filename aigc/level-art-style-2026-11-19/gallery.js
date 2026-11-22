'use strict';
const gallery = document.querySelector('#gallery');
const search = document.querySelector('#search');
const category = document.querySelector('#category');
const viewer = document.querySelector('#viewer');
let filtered = LEVELS.slice();
let selected = 0;
const categories = [...new Set(LEVELS.map(x => x.category))];
for (const c of categories) { const option = document.createElement('option'); option.value = c; option.textContent = c; category.append(option); }
function card(level, index) {
  const article = document.createElement('article'); article.className = 'card';
  const head = document.createElement('div'); head.className = 'card-head';
  const number = document.createElement('span'); number.className = 'number'; number.textContent = String(level.order).padStart(3, '0');
  const title = document.createElement('h2'); title.textContent = level.title;
  const meta = document.createElement('span'); meta.className = 'meta'; meta.textContent = level.category;
  head.append(number, title, meta);
  const pair = document.createElement('div'); pair.className = 'pair';
  for (const original of [true, false]) {
    const figure = document.createElement('figure'); if (original) figure.className = 'source-figure';
    const button = document.createElement('button'); button.className = 'art'; button.setAttribute('aria-label', '放大对照：' + level.title); button.addEventListener('click', () => openViewer(index));
    const img = document.createElement('img'); img.src = (original ? 'originals/' : 'images/') + level.id + '.png'; img.alt = level.title + (original ? '，原图' : '，绒线效果'); img.loading = 'lazy'; img.decoding = 'async'; img.width = 1254; img.height = 1254;
    button.append(img); const caption = document.createElement('figcaption'); caption.textContent = original ? '原关卡源图' : '绒线效果图'; figure.append(button, caption); pair.append(figure);
  }
  const foot = document.createElement('div'); foot.className = 'card-foot'; const id = document.createElement('code'); id.textContent = level.id;
  const link = document.createElement('a'); link.href = 'images/' + level.id + '.png'; link.target = '_blank'; link.rel = 'noopener'; link.textContent = '原尺寸 PNG ↗'; foot.append(id, link);
  article.append(head, pair, foot); return article;
}
function render() {
  const term = search.value.trim().toLocaleLowerCase();
  filtered = LEVELS.filter(x => (!category.value || x.category === category.value) && (!term || (x.id + ' ' + x.title + ' ' + x.category).toLocaleLowerCase().includes(term)));
  gallery.replaceChildren(...filtered.map(card));
  document.querySelector('#count').textContent = filtered.length + ' / ' + LEVELS.length + ' 张';
  document.querySelector('#empty').hidden = filtered.length !== 0;
}
function openViewer(index) {
  selected = (index + filtered.length) % filtered.length;
  const level = filtered[selected];
  document.querySelector('#viewer-title').textContent = level.title + ' · ' + level.id;
  const original = document.querySelector('#original-large'); const result = document.querySelector('#result-large');
  original.src = 'originals/' + level.id + '.png'; original.alt = level.title + ' 原图';
  result.src = 'images/' + level.id + '.png'; result.alt = level.title + ' 绒线效果图'; document.querySelector('#full').href = result.src;
  if (!viewer.open) viewer.showModal();
}
search.addEventListener('input', render); category.addEventListener('change', render);
document.querySelector('#close').addEventListener('click', () => viewer.close());
document.querySelector('#previous').addEventListener('click', () => openViewer(selected - 1));
document.querySelector('#next').addEventListener('click', () => openViewer(selected + 1));
document.addEventListener('keydown', e => { if (!viewer.open) return; if (e.key === 'ArrowLeft') { e.preventDefault(); openViewer(selected - 1); } if (e.key === 'ArrowRight') { e.preventDefault(); openViewer(selected + 1); } });
for (const id of ['compare', 'results']) document.querySelector('#' + id).addEventListener('click', () => {
  document.body.classList.toggle('results-only', id === 'results');
  for (const other of ['compare', 'results']) { const button = document.querySelector('#' + other); button.classList.toggle('active', other === id); button.setAttribute('aria-pressed', String(other === id)); }
});
render();
