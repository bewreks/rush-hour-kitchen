'use strict';

(() => {
  const ART = '../visual-kit-v1';
  const MODELS = '../3d-assets-v1';
  const screen = document.querySelector('#screen');
  const picker = document.querySelector('#screen-picker');
  const settings = document.querySelector('#settings-dialog');
  const tutorial = document.querySelector('#tutorial-dialog');
  const layoutData = window.KITCHEN_LAYOUT;
  const grid = window.KITCHEN_GRID;
  const STEP = grid.stepM;
  const UNIT = grid.unitM;
  const metres = n => new Intl.NumberFormat('ru-RU').format(n);
  const paths = {
    back: 'm14 5-7 7 7 7M7 12h14',
    play: 'm9 5 10 7-10 7Z',
    pause: 'M8 5v14M16 5v14',
    coin: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18ZM15 8h-4a2 2 0 0 0 0 4h2a2 2 0 0 1 0 4H9M12 6v12',
    clock: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18ZM12 7v5l3 2',
    check: 'm5 12 4 4L19 6',
    close: 'm6 6 12 12M18 6 6 18',
    knife: 'm4 20 7-7m0 0L6 8 18 3c3 4-2 9-7 10Z',
    pot: 'M5 10h14v8c0 2-14 2-14 0ZM3 10h18M8 7c-2-2 2-2 0-4M13 7c-2-2 2-2 0-4M18 7c-2-2 2-2 0-4',
    plate: 'M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16ZM12 7a5 5 0 1 0 0 10 5 5 0 0 0 0-10Z',
    bell: 'M4 17h16M6 17c0-12 12-12 12 0M12 5V3M3 20h18',
    warning: 'm12 3 10 18H2ZM12 9v5M12 17v.2',
    pin: 'm8 3 8 0-2 6 4 4H6l4-4ZM12 13v8',
    lock: 'M7 10V7a5 5 0 0 1 10 0v3M5 10h14v11H5ZM12 14v3',
    star: 'm12 3 2.8 5.7 6.2.9-4.5 4.4 1.1 6.2-5.6-3-5.6 3 1.1-6.2L3 9.6l6.2-.9Z',
    reset: 'M4 10a8 8 0 1 1 0 5M4 4v6h6',
    gear: 'M 21.15871 10.38507 L 21.15871 13.61493 L 19.20946 14.06728 L 18.55965 15.63607 L 19.61811 17.33426 L 17.33426 19.61811 L 15.63607 18.55965 L 14.06728 19.20946 L 13.61493 21.15871 L 10.38507 21.15871 L 9.93272 19.20946 L 8.36393 18.55965 L 6.66574 19.61811 L 4.38189 17.33426 L 5.44035 15.63607 L 4.79054 14.06728 L 2.84129 13.61493 L 2.84129 10.38507 L 4.79054 9.93272 L 5.44035 8.36393 L 4.38189 6.66574 L 6.66574 4.38189 L 8.36393 5.44035 L 9.93272 4.79054 L 10.38507 2.84129 L 13.61493 2.84129 L 14.06728 4.79054 L 15.63607 5.44035 L 17.33426 4.38189 L 19.61811 6.66574 L 18.55965 8.36393 L 19.20946 9.93272 Z M 15.1 12 C 15.1 13.71208 13.71208 15.1 12 15.1 C 10.28792 15.1 8.9 13.71208 8.9 12 C 8.9 10.28792 10.28792 8.9 12 8.9 C 13.71208 8.9 15.1 10.28792 15.1 12 Z',
    chart: 'M5 20V12h3v8M11 20V7h3v13M17 20V3h3v17',
    box: 'm3 7 9-4 9 4-9 4ZM3 7v11l9 4 9-4V7M12 11v11',
    chef: 'M6 15C-1 13 3 4 8 6c1-5 7-5 8 0 6-2 9 7 2 9v6H6ZM6 17h12',
    arrow: 'M4 12h16m-6-6 6 6-6 6',
    leaf: 'M5 19C0 7 11 3 21 3c0 10-4 21-16 16ZM5 19 16 8',
    bag: 'M5 8h14l2 13H3ZM8 9V6a4 4 0 0 1 8 0v3',
  };
  const icon = (name, className = '') => `<svg class="icon ${className}" viewBox="0 0 24 24" aria-hidden="true"><path d="${paths[name] || paths.chef}"/></svg>`;
  const recipes = [
    { id: 'salad', name: 'Салат', price: 14, prep: 7, cook: 0, assembly: 3, ingredient: [0, 1], demand: 82 },
    { id: 'burger', name: 'Бургер', price: 24, prep: 3, cook: 10, assembly: 4, ingredient: [2, 3, 0], demand: 90 },
    { id: 'soup', name: 'Суп', price: 20, prep: 5, cook: 12, assembly: 2, ingredient: [0, 4], demand: 65 },
    { id: 'sandwich', name: 'Сэндвич', price: 16, prep: 0, cook: 7, assembly: 3, ingredient: [2, 5], demand: 55 },
    { id: 'stew', name: 'Рагу', price: 22, prep: 8, cook: 9, assembly: 2, ingredient: [0, 4], demand: 60 },
    { id: 'cheese-salad', name: 'Сырный салат', price: 19, prep: 5, cook: 0, assembly: 5, ingredient: [0, 1, 5], demand: 50 },
  ];
  const ingredients = [
    { name: 'Овощи', price: 3 }, { name: 'Зелень', price: 2 }, { name: 'Булка', price: 2 },
    { name: 'Мясо', price: 5 }, { name: 'Бульон', price: 4 }, { name: 'Сыр', price: 4 },
  ];
  const stations = [
    { id: 'fridge', name: 'Холодильник', type: 'Хранение', size: '1,8 м', icon: 'box' },
    { id: 'prep-counter', name: 'Стол разделки', type: 'Подготовка', size: '0,9 м', icon: 'knife' },
    { id: 'single-stove', name: 'Плита', type: 'Горячий цех', size: '1 конфорка', icon: 'pot' },
    { id: 'assembly-counter', name: 'Стол сборки', type: 'Сборка', size: '0,9 м', icon: 'plate' },
    { id: 'serving-hatch', name: 'Окно выдачи', type: 'Выдача', size: 'Фиксированная станция', icon: 'bell', fixed: true },
  ];
  for (const station of stations) layoutData[station.id].name = station.name;
  const placement = window.KitchenPlacement.create(layoutData, () => state.rotations, grid);
  const initialOffsets = () => ({});
  const upgrades = [
    { id: 'knife', name: 'Острый инструмент', effect: 'Разделка быстрее на 20%', price: 60 },
    { id: 'burner', name: 'Мощная конфорка', effect: 'Готовка быстрее на 20%', price: 80 },
    { id: 'counter', name: 'Удобная сборка', effect: 'Сборка быстрее на 20%', price: 60 },
    { id: 'training', name: 'Обучение команды', effect: 'Движение быстрее на 15%', price: 75 },
  ];
  const chefs = [
    {id:'anya', name:'Аня', skill:'cold', label:'Холодный цех'},
    {id:'misha', name:'Миша', skill:'cold', label:'Холодный цех'},
    {id:'timur', name:'Тимур', skill:'hot', label:'Горячий цех'},
    {id:'vera', name:'Вера', skill:'hot', label:'Горячий цех'},
    {id:'sonya', name:'Соня', skill:'all', label:'Универсал'},
    {id:'lev', name:'Лев', skill:'all', label:'Универсал'},
  ];
  const shifts = [
    ['Первый вечер', 'Познакомьтесь со своей кухней', '10 заказов'],
    ['Обеденный поток', 'Справьтесь с первым наплывом', '14 заказов'],
    ['Горячее меню', 'Найдите баланс нагрузки на плиту', '16 заказов'],
    ['Мало места', 'Перестройте тесную кухню', '17 заказов'],
    ['Ограниченная поставка', 'Подберите меню под запасы', '18 заказов'],
    ['Вечер открытия', 'Проведите идеальный вечер', '20 заказов'],
  ];
  const defaults = () => ({ budget: 220, shift: 3, selected: ['salad', 'burger', 'soup'], cart: [10, 5, 5, 4, 4, 2], paid: 0, team: ['anya', 'timur'], priority: 'burger', upgrades: [], boughtThisShift: false, station: 'assembly-counter', layoutVersion: grid.version, rotations: {}, offsets: initialOffsets(), music: 60, effects: 80, shake: false, flashes: false, scale: 100 });
  const state = defaults();
  let savedLayoutVersion = 0;
  try {
    const saved = JSON.parse(localStorage.getItem('rhk-ui-v1') || 'null');
    if (saved && typeof saved === 'object') { savedLayoutVersion = saved.layoutVersion || 0;
      for (const key of ['budget', 'shift', 'paid', 'music', 'effects', 'scale']) if (Number.isFinite(saved[key])) state[key] = Math.max(0, Math.min(10000, saved[key]));
      if (Array.isArray(saved.selected)) state.selected = [...new Set(saved.selected.filter(id => recipes.some(r => r.id === id)))].slice(0, 3);
      if (Array.isArray(saved.cart) && saved.cart.length === 6) state.cart = saved.cart.map(n => Number.isFinite(n) ? Math.min(99, Math.max(0, Math.floor(n))) : 0);
      if (Array.isArray(saved.team) && saved.team.length === 2 && new Set(saved.team).size === 2 && saved.team.every(id => chefs.some(c => c.id === id))) state.team = saved.team;
      if (recipes.some(r => r.id === saved.priority)) state.priority = saved.priority;
      if (stations.some(s => s.id === saved.station)) state.station = saved.station;
      if (Array.isArray(saved.upgrades)) state.upgrades = saved.upgrades.filter(id => upgrades.some(u => u.id === id));
      for (const key of ['shake', 'flashes', 'boughtThisShift']) if (typeof saved[key] === 'boolean') state[key] = saved[key];
      if (saved.rotations && typeof saved.rotations === 'object') for (const station of stations) { const turn=saved.rotations[station.id]; if (!station.fixed && Number.isInteger(turn)) state.rotations[station.id]=((turn%4)+4)%4; }
      if (saved.offsets && typeof saved.offsets === 'object') for (const station of stations) {
        const o = saved.offsets[station.id];
        if (Array.isArray(o) && o.length === 2 && o.every(Number.isSafeInteger)) state.offsets[station.id] = o.map(n => Math.max(-40, Math.min(40, n)));
      }
    }
  } catch { /* Local storage may be unavailable in a private file preview. */ }
  if (savedLayoutVersion !== grid.version) { state.offsets = initialOffsets(); state.rotations = {}; }
  state.shift = Math.min(6, Math.max(1, Math.trunc(state.shift)));
  state.scale = [90, 100, 110].includes(state.scale) ? state.scale : 100;
  delete state.offsets['serving-hatch'];
  let view = 'home';
  let toastTimer;
  let tutorialStep = 0;
  let paused = false;
  let pendingUpgrade = '';
  let drag = null;
  let suppressClick = false;
  const save = () => { try { localStorage.setItem('rhk-ui-v1', JSON.stringify(state)); } catch {} };
  const money = n => new Intl.NumberFormat('ru-RU').format(n);
  const foodArt = (index, cls = 'food-art') => `<span class="${cls}" aria-hidden="true" style="--bx:${index % 3 * 50}%;--by:${index >= 3 ? 100 : 0}%"></span>`;
  const chip = () => `<div class="coin-chip" aria-label="Бюджет ${state.budget}">${icon('coin')}<b>${money(state.budget)}</b></div>`;
  const button = (text, action, cls = '', extra = '') => `<button type="button" class="button ${cls}" data-action="${action}" ${extra}>${text}</button>`;
  const bar = (value, cls = '') => `<div class="bar-track" aria-hidden="true"><span class="bar-fill ${cls}" style="--fill:${value}%"></span></div>`;
  const tabs = active => `<nav class="step-tabs" aria-label="Подготовка к смене">${[['menu', 'Меню'], ['shopping', 'Закупка'], ['layout', 'Кухня']].map(([id, label], i) => `<button type="button" class="step-tab ${id === active ? 'active' : ''}" data-view="${id}" ${id === active ? 'aria-current="step"' : ''}><span class="step-number">${i + 1}</span>${label}</button>`).join('')}</nav>`;
  const header = (title, section, steps = false) => `<header class="view-header"><div class="heading-cluster"><button type="button" class="button home-button" data-view="home">Главное меню</button><div><span class="eyebrow">${section}</span><h1 tabindex="-1">${title}</h1></div></div><div class="header-actions">${steps ? tabs(view) : ''}${chip()}</div></header>`;
  function announce(message) {
    const el = document.querySelector('#announcement');
    el.textContent = message;
    el.classList.add('show');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.remove('show'), 3200);
  }

  function sceneOffset(id, offset=state.offsets[id]) {
    const world=placement.position(id,offset), base=layoutData[id].world, projection=layoutData.projection;
    const delta=world.map((n,i)=>(n-base[i])/UNIT);
    return [0,1].map(axis=>delta[0]*projection.x[axis]+delta[1]*projection.y[axis]);
  }
  const stationVisual = id => window.KITCHEN_ROTATIONS?.[id]?.[state.rotations[id] || 0] || {...layoutData[id], file:id+'-layer.png'};
  function stationTiles(id) { if(grid.stations[id].wallMounted) return 'В стене · ширина 2 м'; const size=placement.rectangles(id,state.offsets[id]).size; return size.slice(0,2).map(n=>n/grid.tileM).join(' × ')+' клетки'; }
  function stationPreview(id) {
    const v = stationVisual(id), b = v.bounds;
    return `<svg role="img" aria-label="${layoutData[id].name}, текущий поворот ${(state.rotations[id] || 0)*90} градусов" viewBox="${b.left*16} ${b.top*11} ${b.width*16} ${b.height*11}"><image href="assets/${v.file}?v=flush-wall-hatch4" width="1600" height="1100"/></svg>`;
  }
  function scene(mode = 'shift') {
    if (mode === 'layout' && layoutData) {
      const projection = layoutData.projection;
      const sorted = [...stations].sort((a, b) => {
        const depth = s => { const world=placement.position(s.id,state.offsets[s.id]); return world[0]-world[1]; };
        return depth(a) - depth(b);
      });
      return `<div class="kitchen-scene rendered-scene layout-scene"><img class="scene-render" src="assets/layout-room.png?v=flush-wall-hatch4" width="1600" height="1100" alt="Прямоугольная кухня в изометрической проекции" fetchpriority="high">${placementGrid()}${sorted.map(s => {
        const o = state.offsets[s.id] || [0, 0];
        const [dx,dy] = sceneOffset(s.id,o);
        const visual = stationVisual(s.id);
        const rect = visual.bounds;
        return `<img class="scene-layer" data-layer="${s.id}" src="assets/${visual.file}?v=flush-wall-hatch4" width="1600" height="1100" alt="" style="--dx:${dx}%;--dy:${dy}%"><button type="button" class="scene-object ${state.station === s.id ? 'selected' : ''}" data-station="${s.id}" aria-keyshortcuts="R Shift+R" data-focus="station-${s.id}" aria-label="${s.name}${s.fixed ? ', фиксированная станция' : ', перетащите или используйте стрелки клавиатуры'}" aria-pressed="${state.station === s.id}" style="--left:${rect.left + dx}%;--top:${rect.top + dy}%;--width:${rect.width}%;--height:${rect.height}%"></button>`;
      }).join('')}</div>`;
    }
    return `<div class="kitchen-scene rendered-scene"><img class="scene-render" src="${MODELS}/kitchen-scene/preview.png?v=flush-wall-hatch4" width="1600" height="1100" alt="Два повара работают в уютной кухне с одной плитой" fetchpriority="high">${mode === 'shift' ? `<div class="scene-bottleneck">${icon('pot')}<span><b>Плита занята</b><small>2 блюда в очереди</small></span><strong>62%</strong></div><span class="scene-ready">${icon('check')}Заготовка готова</span>` : ''}</div>`;
  }

  function teamIssues() {
    const team = chefs.filter(c => state.team.includes(c.id));
    const menu = recipes.filter(r => state.selected.includes(r.id));
    const issues = [];
    if (menu.some(r => r.prep || r.assembly) && !team.some(c => c.skill === 'cold' || c.skill === 'all')) issues.push('Нужен холодный цех или универсал для разделки и сборки.');
    if (menu.some(r => r.cook) && !team.some(c => c.skill === 'hot' || c.skill === 'all')) issues.push('Для горячих блюд нужен повар горячего цеха или универсал.');
    return issues;
  }
  function staff() {
    const editing = view === 'layout';
    const description = skill => skill === 'all' ? 'Любая операция · время ×1,2' : skill === 'cold' ? 'Разделка и сборка · обычная скорость' : 'Плита · обычная скорость';
    const selected = state.team.map(id => chefs.find(c => c.id === id));
    return `<section class="team-section" aria-labelledby="team-title"><div class="team-heading"><h2 id="team-title">${editing ? 'Выберите двух поваров на смену' : 'Команда смены'}</h2><span>${editing ? 'Навыки закреплены за человеком' : 'Состав фиксирован до конца смены'}</span></div>${editing ? `<div class="roster-grid">${chefs.map(c => `<label class="roster-card ${state.team.includes(c.id) ? 'chosen' : ''}"><span class="skill-badge ${c.skill}" aria-hidden="true">${icon(c.skill === 'cold' ? 'knife' : c.skill === 'hot' ? 'pot' : 'chef')}</span><span class="roster-info"><strong>${c.name}</strong><span>${c.label}</span><small>${description(c.skill)}</small></span><input type="checkbox" data-chef="${c.id}" data-focus="chef-${c.id}" ${state.team.includes(c.id) ? 'checked' : ''} aria-label="${c.name}, ${c.label}"></label>`).join('')}</div><p class="role-explanation">Выбрано ${state.team.length} из 2. Чтобы заменить повара, снимите выбор с одного из выбранных. Универсал выполняет любую операцию, но тратит на неё на 20% больше времени. Доставка продуктов и движение одинаковы для всех.</p>` : `<div class="staff-row">${selected.map(c => `<article class="staff-card"><span class="skill-badge ${c.skill}" aria-hidden="true">${icon(c.skill === 'cold' ? 'knife' : c.skill === 'hot' ? 'pot' : 'chef')}</span><div class="staff-info"><strong>${c.name} · ${c.label}</strong><span class="staff-dot">${description(c.skill)}</span></div></article>`).join('')}</div>`}${editing && teamIssues().length ? `<p class="team-warning">${icon('warning')}${teamIssues().join(' ')}</p>` : ''}</section>`;
  }

  function home() {
    return `<div class="game-shell"><div class="home-layout"><section class="home-copy"><span class="eyebrow">Хороший вечер начинается с плана</span><h1 class="sr-only" tabindex="-1">Шеф смены</h1><div class="home-logo-wrap"><img class="home-logo" src="${ART}/ui-elements/27-title-wordmark.png" width="1774" height="887" alt="Шеф смены · Rush Hour Kitchen"></div><p>Выберите меню, распределите работу и превратите маленькую кухню в слаженную команду.</p><div class="home-actions">${button(icon('play') + 'Продолжить', 'continue', 'primary')}${button(icon('chef') + 'Новая игра', 'new-game')}${button(icon('chart') + 'Выбор смены', 'campaign')}${button(icon('gear') + 'Настройки', 'settings')}</div><div class="home-meta">${icon('leaf')}Одиночная игра · Активная пауза</div></section><div class="home-scene">${scene('home')}</div></div></div>`;
  }

  function menu() {
    const hot = recipes.filter(r => state.selected.includes(r.id) && r.cook > 0);
    return `${header('Меню на вечер', `Смена ${state.shift} · Подготовка`, true)}<div class="two-column"><section class="paper"><div class="section-heading"><h2>Что будем готовить?</h2><span class="pill ${state.selected.length === 3 ? 'positive' : ''}">${icon('check')}Выбрано ${state.selected.length} из 3</span></div><div class="recipe-grid">${recipes.map((r, i) => `<button type="button" class="recipe-card" data-recipe="${r.id}" data-focus="recipe-${r.id}" aria-pressed="${state.selected.includes(r.id)}"><span class="selection-check">${icon('check')}</span><span class="recipe-top">${foodArt(i)}<span class="recipe-price">${icon('coin')}${r.price}</span></span><span class="recipe-name">${r.name}</span><span class="recipe-stats"><span>${icon('knife')}${r.prep || '—'}${r.prep ? ' с' : ''}</span><span>${icon('pot')}${r.cook ? r.cook + ' с' : 'Без плиты'}</span><span>${icon('plate')}${r.assembly} с</span></span></button>`).join('')}</div><div class="foot-actions"><span class="menu-summary">Три блюда определяют нагрузку всей кухни.</span>${button('К закупке', 'shopping', 'primary', state.selected.length !== 3 ? 'disabled' : '')}</div></section><aside class="sidebar"><section class="paper clipped"><h2 class="side-title">Прогноз спроса</h2><div class="forecast-list">${recipes.filter(r => state.selected.includes(r.id)).map(r => `<div class="forecast-row"><div class="row-heading"><span>${r.name}</span><small>${r.demand >= 80 ? 'Высокий' : 'Средний'}</small></div>${bar(r.demand, r.cook ? 'amber' : '')}</div>`).join('') || '<p class="muted">Выберите блюда, чтобы увидеть прогноз.</p>'}</div><div class="rule"></div><p class="muted">Ожидаем 16 заказов. Гости предпочитают горячие блюда.</p></section><div class="notice">${icon(hot.length > 1 ? 'warning' : 'check')}<div><strong>${hot.length > 1 ? 'Общая плита' : 'Свободнее в горячем цехе'}</strong>${hot.length > 1 ? `${hot.map(r => r.name).join(', ')} используют одну конфорку. Учитывайте очередь при выборе команды.` : 'Блюда без плиты помогут распределить работу между станциями.'}</div></div></aside></div>`;
  }

  const cartTotal = () => state.cart.reduce((sum, n, i) => sum + n * ingredients[i].price, 0);
  function shopping() {
    const total = cartTotal();
    const available = state.budget + state.paid;
    return `${header('Закупка продуктов', `Смена ${state.shift} · Подготовка`, true)}<div class="two-column"><section class="paper shopping-paper"><div class="shopping-scroll" role="region" aria-label="Таблица закупки ингредиентов" tabindex="0"><table class="shopping-table"><caption>Укажите количество продуктов на предстоящую смену.</caption><thead><tr><th scope="col">Ингредиент</th><th scope="col">Цена</th><th scope="col">Количество</th><th scope="col">Сумма</th></tr></thead><tbody>${ingredients.map((item, i) => `<tr><th scope="row"><span class="ingredient-name">${foodArt(i, 'ingredient-art')}${item.name}</span></th><td>${item.price}</td><td><span class="stepper"><button type="button" data-quantity="${i}" data-delta="-1" data-focus="minus-${i}" aria-label="Уменьшить: ${item.name}" ${state.cart[i] === 0 ? 'disabled' : ''}>−</button><output aria-label="Количество: ${item.name}">${state.cart[i]}</output><button type="button" data-quantity="${i}" data-delta="1" data-focus="plus-${i}" aria-label="Увеличить: ${item.name}" ${state.cart[i] === 99 ? 'disabled' : ''}>+</button></span></td><td>${money(item.price * state.cart[i])}</td></tr>`).join('')}</tbody></table></div></section><aside class="sidebar"><section class="paper clipped"><span class="eyebrow">Без лишних запасов</span><h2 class="side-title">Закупка по прогнозу</h2><p class="shopping-hint muted">Подберём ингредиенты для четырёх порций каждого выбранного блюда. Количества можно изменить.</p>${button(icon('bag') + 'Подобрать продукты', 'forecast', 'wide')}<div class="total-line shopping-total"><span>К оплате</span><b>${money(total)}</b></div><div class="total-line"><span class="muted">Останется</span><strong>${money(available - total)}</strong></div>${state.paid ? '<span class="pill positive">Текущая закупка оплачена</span>' : ''}</section><div class="notice ${total <= available ? 'success' : ''}">${icon(total <= available ? 'box' : 'warning')}<div><strong>${total <= available ? 'Запасы переходят между сменами' : 'Недостаточно денег'}</strong>${total <= available ? 'Общие ингредиенты пригодятся для нескольких блюд.' : 'Уменьшите количество продуктов или измените меню.'}</div></div></aside></div><div class="foot-actions">${button('К меню', 'menu')}${button(state.paid === total && state.paid > 0 ? 'К расстановке' : 'Оплатить и к расстановке', 'buy-products', 'primary', total > available || total === 0 ? 'disabled' : '')}</div>`;
  }

  function layoutCrew() {
    const issues=teamIssues();
    return `<section class="layout-crew" aria-labelledby="layout-crew-title"><div class="crew-heading"><h2 id="layout-crew-title">Команда на смену</h2><strong class="${state.team.length===2&&!issues.length ? '' : 'crew-warning'}">${state.team.length} из 2</strong><span>Для замены снимите выбор с одного повара</span></div><div class="crew-cards">${chefs.map(c=>`<label class="crew-card ${state.team.includes(c.id) ? 'chosen' : ''}"><span class="skill-badge ${c.skill}" aria-hidden="true">${icon(c.skill==='cold'?'knife':c.skill==='hot'?'pot':'chef')}</span><span class="crew-person"><strong>${c.name}</strong><span>${c.label}</span></span><input type="checkbox" data-chef="${c.id}" data-focus="chef-${c.id}" ${state.team.includes(c.id)?'checked':''} aria-label="${c.name}, ${c.label}"></label>`).join('')}</div><p class="crew-skills"><span><b>Холодный:</b> разделка, сборка</span><span><b>Горячий:</b> плита</span><span><b>Универсал:</b> всё, время ×1,2</span></p>${issues.length?`<p class="crew-warning">${issues.join(' ')}</p>`:''}</section>`;
  }
  function layout() {
    const s=stations.find(item=>item.id===state.station), issues=placementIssues();
    return `${header('Расстановка кухни',`Смена ${state.shift} · Подготовка`,true)}<div class="layout-workspace"><section class="room-stage layout-room"><div class="stage-toolbar"><span>Кухня ${grid.roomM.slice(0,2).map(metres).join(' × ')} м</span><span>Плитка и шаг ${metres(STEP)} м</span></div><div class="layout-canvas">${scene('layout')}</div><div class="layout-control-hint">Мышь — перенос · Стрелки — шаг · R / Shift+R — поворот</div></section><aside class="paper layout-inspector" aria-label="Выбранная станция"><div class="inspector-heading"><div class="station-preview">${stationPreview(s.id)}</div><div><span class="eyebrow">${s.type}</span><h2>${s.name}</h2><p class="station-tiles">${stationTiles(s.id)}</p><span class="inspector-meta">${s.size}</span></div></div>${s.fixed?'<p class="fixed-station-note">Выдача закреплена в стене. Проём сквозной.</p>':`<div class="inspector-rotation"><span>Поворот ${(state.rotations[s.id]||0)*90}°</span>${button('Повернуть 90° · R','rotate-station','small','data-focus="rotate-station" aria-keyshortcuts="R"')}</div>`}<p id="placement-feedback" class="placement-feedback" data-valid="${!placement.reason(s.id,state.offsets[s.id],state.offsets)}">${placementFeedback(s.id,state.offsets[s.id])}</p><div class="compact-legend"><span><i class="swatch valid"></i>Можно установить</span><span><i class="swatch invalid"></i>Установка запрещена</span><span><i class="swatch access"></i>Подход повара · 1 клетка</span></div>${button(icon('reset')+'Сбросить план','reset-layout','small wide')}<p class="inspector-hint">${s.fixed?"Сменный модуль закреплён в стене. Синий подход должен оставаться свободным.":"Нажмите зелёную клетку или перетащите станцию. Синий подход должен оставаться свободным."}</p></aside></div>${layoutCrew()}<div class="foot-actions layout-footer">${button('К закупке','shopping','small')}<p class="layout-plan-status ${issues.length?'crew-warning':''}">${issues.length?issues[0]:state.team.length!==2?'Выберите двух поваров':teamIssues().length?'Команда не подходит к меню':'План готов к запуску'}</p>${button(icon('play')+'Начать смену','start-shift','primary',state.team.length!==2||teamIssues().length||issues.length?'disabled':'')}</div>`;
  }

  function shift() {
    const orders = [{ id: 'burger', time: 42, status: 'Ожидает сборки' }, { id: 'soup', time: 18, status: 'Ожидает плиту' }, { id: 'salad', time: 51, status: 'На разделке' }];
    return `<header class="shift-header"><div class="hud-group"><h1 tabindex="-1">Смена ${state.shift}</h1>${paused ? '<span class="pill pause-status" role="status">Пауза · можно менять план</span>' : ''}<span class="hud-divider"></span><span class="hud-value">${icon('coin')}${money(state.budget)}</span><span class="hud-value">${icon('clock')}02:18</span></div><div class="hud-group"><span class="hud-counter">${icon('bell')}Выдано 7</span><span class="hud-counter danger">${icon('close')}Потеряно 1</span><button type="button" class="icon-button" data-action="tutorial" aria-label="Советы шефа">${icon('chef')}</button><button type="button" class="icon-button" data-action="settings" aria-label="Настройки">${icon('gear')}</button><button type="button" class="button small" data-action="toggle-pause" data-focus="toggle-pause" aria-pressed="${paused}">${icon(paused ? 'play' : 'pause')}${paused ? 'Продолжить' : 'Пауза'}</button></div></header><div class="shift-grid"><section><div class="room-stage">${scene('shift')}</div>${staff()}<div class="shift-bottom"><p>Навыки поваров фиксированы. Приоритетный заказ выполняется первым.</p>${button('Итоги смены', 'results', 'small')}</div></section><aside class="shift-side"><div class="side-header"><h2>Заказы</h2><span class="subtle-label">3 в работе</span></div>${orders.map(order => {
      const index = recipes.findIndex(r => r.id === order.id);
      const r = recipes[index];
      const pinned = state.priority === order.id;
      return `<article class="order-ticket ${order.time < 20 ? 'urgent' : ''}"><div class="order-head">${foodArt(index)}<div class="order-name"><h2>${r.name}</h2><span class="subtle-label">${order.status}</span></div><span class="order-time">${icon('clock')}${order.time} с</span></div>${bar(Math.round(order.time / 65 * 100), order.time < 20 ? 'amber' : '')}<div class="order-footer"><span>${order.time < 20 ? 'Гость скоро уйдёт' : 'Гость ждёт'}</span><button type="button" class="priority-button" data-priority="${order.id}" data-focus="priority-${order.id}" aria-pressed="${pinned}">${icon('pin')}${pinned ? 'В приоритете' : 'Приоритет'}</button></div></article>`;
    }).join('')}</aside></div>`;
  }

  function results() {
    return `${header('Итоги смены', 'Вечер закончен')}<div class="results-shell"><section class="paper"><div class="result-top"><span class="eyebrow">Смена 3 · Горячее меню</span><h2 class="result-headline">Хорошая работа, шеф!</h2><div class="stars" aria-label="Две звезды из трёх">${icon('star')}${icon('star')}${icon('star', 'empty')}</div><p class="muted result-summary">Пример отчёта: обслужено 12 гостей из 16.</p></div><div class="results-columns"><dl class="finance-list">${[['bell', 'Выдано заказов', '12 из 16'], ['coin', 'Выручка', '240'], ['box', 'Закупка', '−94'], ['gear', 'Расходы', '−50'], ['warning', 'Штрафы', '−8']].map(([i, label, value]) => `<div class="finance-row"><dt>${icon(i)}${label}</dt><dd>${value}</dd></div>`).join('')}<div class="finance-row total"><dt>Результат смены</dt><dd>+88</dd></div></dl><section><h2 class="analysis-title">Где терялось время</h2>${[['Ожидание плиты', 56], ['Переходы', 28], ['Нет продукта', 16]].map(([label, percent]) => `<div class="analysis-block"><div class="row-heading"><span>${label}</span><strong>${percent}%</strong></div>${bar(percent, 'amber')}</div>`).join('')}<div class="notice">${icon('pot')}<div><strong>Разгрузите плиту</strong>Попробуйте блюдо без горячего этапа или улучшите конфорку.</div></div></section></div><div class="foot-actions">${button(icon('reset') + 'Изменить план', 'menu')}${button('К улучшениям', 'upgrades', 'primary')}</div></section></div>`;
  }

  const reserveCost = () => recipes.filter(r => state.selected.includes(r.id)).reduce((total, r) => total + r.ingredient.reduce((sum, i) => sum + ingredients[i].price * 4, 0), 0);
  function upgradesView() {
    const selected = upgrades.find(u => u.id === pendingUpgrade);
    const cost = selected?.price || 0;
    const remaining = state.budget - cost;
    return `${header('Улучшения кухни', 'Перед следующей сменой')}<section class="upgrade-summary paper"><strong>Не более одного нового улучшения за смену</strong><p>Выберите вариант или пропустите покупку. Деньги спишутся только при нажатии «Готовиться к смене».</p></section><fieldset class="upgrade-options"><legend class="sr-only">Выбор одного улучшения</legend><div class="upgrade-grid">${upgrades.map((u, i) => {
      const bought = state.upgrades.includes(u.id);
      const unavailable = bought || state.boughtThisShift || state.budget < u.price;
      return `<label class="paper upgrade-card ${bought ? 'bought' : ''} ${pendingUpgrade === u.id ? 'chosen' : ''}"><span class="upgrade-art" aria-hidden="true" style="--bx:${i * 100 / 3}%"></span><span class="upgrade-info"><span class="upgrade-title">${u.name}</span><span class="upgrade-effect">${u.effect}</span><span class="upgrade-choice"><input type="radio" name="upgrade" value="${u.id}" data-focus="upgrade-${u.id}" ${pendingUpgrade === u.id ? 'checked' : ''} ${unavailable ? 'disabled' : ''}>${bought ? 'Установлено' : state.boughtThisShift ? 'Лимит этой смены использован' : `${u.price} · ${state.budget < u.price ? 'Не хватает денег' : 'Выбрать'}`}</span></span></label>`;
    }).join('')}</div><label class="skip-upgrade"><input type="radio" name="upgrade" value="" data-focus="upgrade-skip" ${!pendingUpgrade ? 'checked' : ''}>Без нового улучшения · 0</label></fieldset><section class="paper upgrade-checkout"><div><strong>К оплате: ${cost}</strong><span>Останется: ${remaining}</span></div><p class="${remaining < reserveCost() ? 'reserve-warning' : ''}">${icon('bag')}Оставьте деньги на следующую закупку. Ориентир по текущему меню: ${reserveCost()} на 4 порции каждого блюда.${remaining < reserveCost() ? ' Остатка не хватит на этот прогноз: пропустите улучшение или сократите следующее меню и закупку.' : ''}</p>${state.boughtThisShift ? '<p>В этой смене улучшение уже куплено. Новая оплата не потребуется.</p>' : ''}</section><div class="foot-actions">${button('К итогам', 'results')}${button('Готовиться к смене' + (cost ? ` · Оплатить ${cost}` : ''), 'next-shift', 'primary')}</div>`;
  }

  function campaign() {
    return `${header('Неделя на кухне', 'Кампания · Шесть смен')}<div class="campaign-grid">${shifts.map(([title, description, count], i) => `<button type="button" class="campaign-card ${i === 2 ? 'current' : ''}" data-shift="${i + 1}" ${i > 2 ? 'disabled' : ''}><span class="campaign-image"><img src="${i === 0 ? ART + '/ui/05-shift-gameplay-v2.png' : i === 1 ? MODELS + '/kitchen-scene/preview.png' : ART + '/ui/04-layout-planning.png'}" width="1672" height="941" alt="" loading="${i > 2 ? 'lazy' : 'eager'}"><span class="campaign-number">${i + 1}</span></span><span class="campaign-body"><span class="campaign-title">${title}</span><span class="campaign-description">${description}</span><span class="campaign-status">${i < 2 ? icon('star', 'gold') + icon('star', 'gold') + 'Завершено' : i === 2 ? icon('play') + 'Продолжить' : icon('lock') + 'После предыдущей смены'}<span class="campaign-count">${count}</span></span></span></button>`).join('')}</div>`;
  }

  const views = { home, menu, shopping, layout, shift, results, upgrades: upgradesView, campaign };
  function render(focusHeading = false) {
    const previousFocus = document.activeElement?.dataset.focus;
    screen.dataset.view = view;
    screen.innerHTML = `<div class="game-shell">${views[view]()}</div>`;
    picker.value = view;
    document.title = `Шеф смены · ${picker.selectedOptions[0].textContent}`;
    if (focusHeading) screen.querySelector('h1')?.focus();
    else if (previousFocus) {
      const target = screen.querySelector(`[data-focus="${CSS.escape(previousFocus)}"]`);
      const fallback = target?.closest('.stepper')?.querySelector('button:not(:disabled)') || screen.querySelector('[data-action="next-shift"]') || screen.querySelector('h1');
      (target && !target.disabled ? target : fallback)?.focus();
    }
    save();
  }
  function route(target, focusHeading = true) {
    if (settings.open) settings.close('navigate');
    if (tutorial.open) tutorial.close('navigate');
    if (target === 'pause' || target === 'settings' || target === 'tutorial') {
      view = 'shift'; render(focusHeading);
      history.replaceState(null, '', '#' + target);
      if (target === 'pause') { paused = true; render(); } else if (target === 'settings') openSettings(); else openTutorial();
      return;
    }
    view = Object.hasOwn(views, target) ? target : 'home';
    history.replaceState(null, '', '#' + view);
    render(focusHeading);
  }
  function refund() {
    if (state.paid) { state.budget += state.paid; state.paid = 0; }
  }
  function forecast() {
    refund();
    state.cart = ingredients.map(() => 0);
    recipes.filter(r => state.selected.includes(r.id)).forEach(r => r.ingredient.forEach(i => { state.cart[i] += 4; }));
    render(); announce('Подобраны продукты для четырёх порций каждого блюда.');
  }
  function position(id, offset = state.offsets[id] || [0, 0]) {
    return placement.position(id,offset);
  }
  function canPlace(id, offset) { return !placement.reason(id, offset, state.offsets); }
  function placementIssues() {
    return stations.map(s => placement.reason(s.id, state.offsets[s.id], state.offsets)).filter(Boolean);
  }
  function moveStation(offset) {
    const station = stations.find(s => s.id === state.station);
    if (station.fixed) return false;
    const problem = placement.reason(station.id, offset, state.offsets);
    if (problem) { announce(problem); return false; }
    state.offsets[station.id] = offset;
    render();
    screen.querySelector(`[data-station="${station.id}"]`)?.focus();
    announce(`${station.name}: новое место сохранено.`);
    return true;
  }
  function rotateStation(delta = 1) {
    const station = stations.find(s => s.id === state.station);
    if (station.fixed || drag) return;
    const turn = ((state.rotations[station.id] || 0) + delta + 4) % 4;
    const rotations = {...state.rotations, [station.id]: turn};
    const problem = placement.reason(station.id, state.offsets[station.id], state.offsets, rotations);
    if (problem) { announce('Поворот невозможен. ' + problem); return; }
    const fromButton = document.activeElement?.dataset.action === 'rotate-station';
    state.rotations[station.id] = turn;
    render();
    if (!fromButton) screen.querySelector(`[data-station="${station.id}"]`)?.focus();
    announce(`${station.name}: поворот ${turn*90}°. Рабочий подход обновлён.`);
  }
  function nudge(direction) {
    const next = [...(state.offsets[state.station] || [0, 0])];
    next[direction[0] === 'x' ? 0 : 1] += (direction[1] === '+' ? 1 : -1) * (STEP / UNIT);
    moveStation(placement.snap(state.station, next, state.offsets, direction[0] === 'x' ? 0 : 1));
  }
  function floorProjection(x, y) {
    const b = layoutData.fridge, p = layoutData.projection;
    return b.foot.map((n, axis) => n + (x-b.world[0])/UNIT*p.x[axis] + (y-b.world[1])/UNIT*p.y[axis]);
  }
  function floorPolygon(rect) {
    return [[rect.min[0],rect.min[1]],[rect.max[0],rect.min[1]],[rect.max[0],rect.max[1]],[rect.min[0],rect.max[1]]].map(([x,y])=>floorProjection(x,y).join(',')).join(' ');
  }
  function accessOverlay(id, offset) {
    const box=placement.rectangles(id,offset), selected=id===state.station;
    const start=floorProjection(...box.accessCenter);
    const end=floorProjection(...box.accessCenter.map((v,i)=>v-box.front[i]*(grid.accessM*.4)));
    return `<g class="access-marker ${selected ? 'selected-access' : ''}" data-access="${id}"><polygon points="${floorPolygon({min:box.access.min.map(n=>n+grid.tileM*.02),max:box.access.max.map(n=>n-grid.tileM*.02)})}"/><path d="M${start.join(',')} L${end.join(',')}" marker-end="url(#access-arrow)"/><title>${layoutData[id].name}: подход повара, не занимать</title></g>`;
  }
  function placementFeedback(id, offset, pending = false) {
    const problem=placement.reason(id,offset,state.offsets);
    return problem ? `× ${pending ? 'Здесь нельзя поставить' : 'Положение недопустимо'}: ${problem}` : `✓ ${pending ? 'Можно отпустить станцию' : 'Положение допустимо'}`;
  }
  function footprintOverlay(offset) {
    const id=state.station; if(grid.stations[id].wallMounted) return ''; const box=placement.rectangles(id,offset);
    const problem=placement.reason(id,offset,state.offsets);
    return `<g class="current-footprint ${problem ? 'invalid-footprint' : 'valid-footprint'}" data-current-footprint="${id}"><polygon points="${floorPolygon(box.body)}"/><title>Габариты выбранной станции: ${problem || 'установка допустима'}</title></g>`;
  }
  function placementGrid() {
    const id=state.station, fixed=stations.find(s=>s.id===id).fixed;
    let cells='';
    if (!fixed) for(const target of placement.targets(id,state.offsets)) {
      const [wx,wy]=target.nominal;
      const points=floorPolygon({min:[wx-grid.tileM*.48,wy-grid.tileM*.48],max:[wx+grid.tileM*.48,wy+grid.tileM*.48]});
      cells+=`<polygon points="${points}" class="placement-cell ${target.problem ? 'invalid' : 'valid'}" data-cell="${target.offset.join(',')}"><title>${target.problem || 'Можно установить станцию станции в эту клетку'}</title></polygon>`;
    }
    const body=floorPolygon(placement.rectangles(id,state.offsets[id]).body);
    return `<svg class="placement-grid" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true"><defs><marker id="access-arrow" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="4" markerHeight="4" orient="auto-start-reverse"><path d="M0 0 L10 5 L0 10 Z" fill="#164c70"/></marker><mask id="current-footprint-mask" maskUnits="userSpaceOnUse" x="0" y="0" width="100" height="100"><rect width="100" height="100" fill="white"/><polygon data-placement-mask points="${body}" fill="black"/></mask></defs><g mask="url(#current-footprint-mask)">${cells}</g>${footprintOverlay(state.offsets[id])}<g class="access-overlays">${stations.map(s=>accessOverlay(s.id,state.offsets[s.id])).join('')}</g></svg>`;
  }
  function updatePlacementPreview(offset) {
    const id=state.station, problem=placement.reason(id,offset,state.offsets);
    const footprint=screen.querySelector('[data-current-footprint]');
    if(footprint) footprint.outerHTML=footprintOverlay(offset);
    const mask=screen.querySelector('[data-placement-mask]');
    if(mask) mask.setAttribute('points',floorPolygon(placement.rectangles(id,offset).body));
    const feedback=screen.querySelector('#placement-feedback');
    if(feedback) {feedback.textContent=placementFeedback(id,offset,true);feedback.dataset.valid=String(!problem);}
  }
  function openSettings() {
    document.querySelector('#music-volume').value = state.music;
    document.querySelector('#effects-volume').value = state.effects;
    document.querySelector('#music-value').textContent = state.music + '%';
    document.querySelector('#effects-value').textContent = state.effects + '%';
    document.querySelector('#shake-setting').checked = state.shake;
    document.querySelector('#flash-setting').checked = state.flashes;
    document.querySelector('#interface-scale').value = state.scale;
    if (!settings.open) settings.showModal();
  }
  const tips = [
    ['У плиты очередь', 'Нажмите «Пауза» или Пробел: кухня остановится, а приоритеты заказов останутся доступны. Выберите срочный заказ и измените его приоритет. Настройки открываются отдельно кнопкой с шестерёнкой.'],
    ['Подберите команду под меню', 'Перед сменой выберите двух из шести поваров. Холодный цех делает разделку и сборку, горячий — готовку на плите. Универсал умеет всё, но тратит на операции на 20% больше времени. Во время смены состав не меняется.'],
    ['Меню меняет всю кухню', 'Бургер и суп конкурируют за плиту. Салат освобождает горячий цех, но увеличивает нагрузку на разделку.'],
  ];
  function updateTip() {
    const [title, copy] = tips[tutorialStep];
    document.querySelector('#tutorial-title').textContent = title;
    document.querySelector('#tutorial-copy').textContent = copy;
    tutorial.querySelector('.eyebrow').textContent = `Совет шефа · ${tutorialStep + 1} из 3`;
    document.querySelector('#tutorial-next').textContent = tutorialStep === 2 ? 'Понятно' : 'Дальше';
  }
  function openTutorial() { tutorialStep = 0; updateTip(); if (!tutorial.open) tutorial.showModal(); }
  const actions = {
    continue: () => route(state.paid ? 'shift' : 'menu'),
    'new-game': () => { Object.assign(state, defaults()); paused = false; pendingUpgrade = ''; route('menu'); },
    settings: openSettings,
    'start-shift': () => { if (state.team.length !== 2 || teamIssues().length || placementIssues().length) return; paused = false; route('shift'); },
    'toggle-pause': () => { paused = !paused; render(); announce(paused ? 'Активная пауза. Приоритеты заказов доступны.' : 'Смена продолжена.'); },
    tutorial: openTutorial,
    forecast,
    'buy-products': () => {
      const total = cartTotal();
      if (!total || total > state.budget + state.paid) return;
      refund(); state.budget -= total; state.paid = total; route('layout'); announce(`Закупка оплачена: ${total}.`);
    },
    'rotate-station': () => rotateStation(1),
    'reset-layout': () => { state.offsets = initialOffsets(); state.rotations = {}; render(); announce('Исходная расстановка восстановлена.'); },
    'next-shift': () => { const upgrade = upgrades.find(u => u.id === pendingUpgrade); if (upgrade && !state.boughtThisShift && !state.upgrades.includes(upgrade.id)) { if (state.budget < upgrade.price) return announce('Не хватает денег. Измените выбор.'); state.budget -= upgrade.price; state.upgrades.push(upgrade.id); } pendingUpgrade = ''; state.shift = Math.min(6, state.shift + 1); state.paid = 0; state.boughtThisShift = false; route('menu'); },
    ...Object.fromEntries(Object.keys(views).map(id => [id, () => route(id)])),
  };
  screen.addEventListener('click', event => {
    if (suppressClick) { suppressClick = false; return; }
    const cell = event.target.closest('[data-cell]');
    if (cell) return moveStation(cell.dataset.cell.split(',').map(Number));
    const el = event.target.closest('button');
    if (!el || el.disabled) return;
    if (el.dataset.view) return route(el.dataset.view);
    if (el.dataset.action) return actions[el.dataset.action]?.();
    if (el.dataset.recipe) {
      const id = el.dataset.recipe;
      if (state.selected.includes(id)) { refund(); state.selected = state.selected.filter(item => item !== id); }
      else if (state.selected.length < 3) { refund(); state.selected.push(id); }
      else return announce('Сначала уберите одно из трёх выбранных блюд.');
      render();
    } else if (el.dataset.quantity !== undefined) {
      const index = Number(el.dataset.quantity); refund(); state.cart[index] = Math.max(0, Math.min(99, state.cart[index] + Number(el.dataset.delta))); render();
    } else if (el.dataset.station) { state.station = el.dataset.station; render(); }
    else if (el.dataset.nudge) nudge(el.dataset.nudge);
    else if (el.dataset.priority) { state.priority = state.priority === el.dataset.priority ? '' : el.dataset.priority; render(); announce(state.priority ? 'Заказ получил высокий приоритет.' : 'Приоритет заказа снят.'); }
     else if (el.dataset.shift) { state.shift = Number(el.dataset.shift); route('menu'); }
  });
  screen.addEventListener('change', event => {
    if (event.target.name === 'upgrade') { pendingUpgrade = event.target.value; render(); return; }
    if (event.target.dataset.chef) { const id = event.target.dataset.chef; if (state.team.includes(id)) state.team = state.team.filter(c => c !== id); else if (state.team.length < 2) state.team.push(id); else announce('Выберите только двух поваров. Сначала снимите выбор с одного из выбранных.'); render(); }
  });
  screen.addEventListener('focusin', event => {
    const handle = event.target.closest('[data-station]');
    if (view === 'layout' && handle && state.station !== handle.dataset.station) {
      state.station = handle.dataset.station;
      render();
      screen.querySelector(`[data-station="${state.station}"]`)?.focus();
    }
  });
  screen.addEventListener('pointerdown', event => {
    const handle = event.target.closest('[data-station]');
    if (view !== 'layout' || !handle || event.button !== 0 || !event.isPrimary) return;
    const id = handle.dataset.station;
    state.station = id;
    render();
    screen.querySelector(`[data-station="${id}"]`)?.focus();
    if (stations.find(s => s.id === id).fixed) return;
    const rect = screen.querySelector('.layout-scene').getBoundingClientRect();
    drag = { id, x:event.clientX, y:event.clientY, rect, offset:[...(state.offsets[id] || [0,0])], moved:false, next:null };
    event.preventDefault();
  });
  document.addEventListener('pointermove', event => {
    if (!drag) return;
    const dx = (event.clientX - drag.x) / drag.rect.width * 100;
    const dy = (event.clientY - drag.y) / drag.rect.height * 100;
    if (Math.hypot(event.clientX-drag.x,event.clientY-drag.y) < 4 && !drag.moved) return;
    drag.moved = true;
    const projection = layoutData.projection;
    const a=projection.x[0], b=projection.y[0], c=projection.x[1], d=projection.y[1], det=a*d-b*c;
    const raw = [drag.offset[0] + (dx*d-dy*b)/det, drag.offset[1] + (dy*a-dx*c)/det];
    const snapped = placement.snap(drag.id,raw,state.offsets);
    drag.next = snapped;
    const valid = canPlace(drag.id,snapped);
    const [px,py]=sceneOffset(drag.id,snapped);
    const layer=screen.querySelector(`[data-layer="${drag.id}"]`);
    layer.style.setProperty('--dx',px+'%'); layer.style.setProperty('--dy',py+'%');
    const handle=screen.querySelector(`[data-station="${drag.id}"]`), bounds=stationVisual(drag.id).bounds;
    handle.style.setProperty('--left',bounds.left+px+'%'); handle.style.setProperty('--top',bounds.top+py+'%');
    handle.classList.toggle('blocked',!valid); handle.classList.add('dragging');
    updatePlacementPreview(snapped);
    const marker=screen.querySelector(`[data-access="${drag.id}"]`);
    if(marker) { marker.outerHTML=accessOverlay(drag.id,snapped); screen.querySelector(`[data-access="${drag.id}"]`).classList.toggle('blocked-access',!valid); }
  });
  document.addEventListener('pointerup', () => {
    if (!drag) return;
    const ended=drag; drag=null;
    if (ended.moved) { suppressClick=true; setTimeout(() => {suppressClick=false;},0); if (!moveStation(ended.next)) render(); }
  });
  document.addEventListener('pointercancel', () => { if (drag) {drag=null;render();} });
  window.addEventListener('blur', () => { if (drag) {drag=null;render();} });
  picker.addEventListener('change', () => route(picker.value));
  window.addEventListener('hashchange', () => route(location.hash.slice(1), true));
  settings.addEventListener('input', event => {
    if (event.target.id === 'music-volume') { state.music = Number(event.target.value); document.querySelector('#music-value').textContent = state.music + '%'; }
    if (event.target.id === 'effects-volume') { state.effects = Number(event.target.value); document.querySelector('#effects-value').textContent = state.effects + '%'; }
    save();
  });
  settings.addEventListener('change', event => {
    if (event.target.id === 'shake-setting') state.shake = event.target.checked;
    if (event.target.id === 'flash-setting') state.flashes = event.target.checked;
    if (event.target.id === 'interface-scale') { state.scale = Number(event.target.value); document.documentElement.style.setProperty('--ui-scale', state.scale / 100); }
    save();
  });
  settings.addEventListener('close', () => {
    const value = settings.returnValue; settings.returnValue = '';
    if (value === 'restart') route('menu');
    else if (value === 'home') route('home');
    else if (location.hash === '#pause') { history.replaceState(null, '', '#shift'); picker.value = 'shift'; }
  });
  tutorial.addEventListener('close', () => { tutorial.returnValue = ''; if (location.hash === '#tutorial') { history.replaceState(null, '', '#shift'); picker.value = 'shift'; } });
  document.querySelector('#tutorial-next').addEventListener('click', () => { if (tutorialStep === 2) tutorial.close('done'); else { tutorialStep++; updateTip(); } });
  document.addEventListener('keydown', event => {
    if (settings.open || tutorial.open) return;
    if (view === 'layout' && event.code === 'KeyR' && !event.repeat && !event.ctrlKey && !event.metaKey && !event.altKey && !event.target.closest('input,select,textarea,[contenteditable="true"]')) { event.preventDefault(); rotateStation(event.shiftKey ? -1 : 1); return; }
    if (view === 'layout' && (event.target.closest('[data-station]') || event.target === screen) && ['ArrowLeft','ArrowRight','ArrowUp','ArrowDown'].includes(event.key)) { event.preventDefault(); nudge({ArrowLeft:'x-',ArrowRight:'x+',ArrowUp:'y+',ArrowDown:'y-'}[event.key]); return; }
    if (event.target.closest('button,a,input,select,textarea,[contenteditable="true"]')) return;
    if (event.code === 'Space' && view === 'shift') { event.preventDefault(); actions['toggle-pause'](); }
  });
  document.documentElement.style.setProperty('--ui-scale', state.scale / 100);
  document.querySelector('.skip-link').addEventListener('click', event => { event.preventDefault(); screen.focus(); });
  route(location.hash.slice(1) || 'home', false);
})();


