/* Раскладка буклета: две стороны A5, автоматическое деление списка по высоте.
   Скрипт работает прямо в предпросмотре WebView2 и при печати PDF. */
(function () {
  'use strict';

  function pxFromMm(mm) {
    return mm * 96 / 25.4;
  }

  function finish() {
    document.body.style.visibility = 'visible';
    document.documentElement.dataset.afishaReady = '1';
  }

  function init() {
    let front = null;
    let back = null;

    try {
      const sheets = Array.from(document.querySelectorAll('.sheet'));
      front = sheets.map(s => s.querySelector('.half--front')).find(Boolean);
      back = sheets.map(s => s.querySelector('.half--back')).find(Boolean);

      if (!front || !back) {
        finish();
        return;
      }

      const frontInner = front.querySelector('.half__inner');
      const backInner = back.querySelector('.half__inner');
      let frontEntriesWrap = front.querySelector('.entries');
      let backEntriesWrap = back.querySelector('.entries');
      const usesEntryWrap = Boolean(frontEntriesWrap && backEntriesWrap);
      if (!frontEntriesWrap) frontEntriesWrap = frontInner;
      if (!backEntriesWrap) backEntriesWrap = backInner;

      const frontHeader = front.querySelector('[data-header]');
      const backHeader = back.querySelector('[data-header]');
      const frontEntries = Array.from(front.querySelectorAll('[data-entry]'));
      const backEntries = Array.from(back.querySelectorAll('[data-entry]'));
      const contacts = back.querySelector('[data-contacts]');
      const n = frontEntries.length;

      // Шапка и записи масштабируются независимо.
      const cssHeaderScale = parseFloat(
        getComputedStyle(document.documentElement).getPropertyValue('--afisha-header-scale')
      );
      const headerScale = usesEntryWrap && Number.isFinite(cssHeaderScale)
        ? Math.min(Math.max(cssHeaderScale, 0.8), 1.8)
        : 1;

      if (frontHeader) frontHeader.style.zoom = headerScale;
      if (backHeader) backHeader.style.zoom = headerScale;

      function halfInfo(half) {
        const rect = half.getBoundingClientRect();
        const style = getComputedStyle(half);
        const padTop = parseFloat(style.paddingTop) || 0;
        const padBottom = parseFloat(style.paddingBottom) || 0;
        const header = half.querySelector('[data-header]');
        const headerBottom = header
          ? header.getBoundingClientRect().bottom - rect.top
          : padTop;
        return {
          rect,
          padTop,
          limit: rect.height - padBottom,
          headerBottom
        };
      }

      function measure() {
        const f = halfInfo(front);
        const b = halfInfo(back);

        const rects = frontEntries.map(entry => {
          const r = entry.getBoundingClientRect();
          return { top: r.top - f.rect.top, bottom: r.bottom - f.rect.top };
        });

        const spans = rects.map((r, i) => {
          if (i + 1 < rects.length) return rects[i + 1].top - r.top;
          return r.bottom - r.top;
        });

        const firstTop = rects.length ? rects[0].top : f.headerBottom;
        let k = 0;
        let y = firstTop;

        for (let i = 0; i < n; i++) {
          if (y + spans[i] <= f.limit + 0.5) {
            y += spans[i];
            k++;
          } else {
            break;
          }
        }

        const backRects = backEntries.map(entry => {
          const r = entry.getBoundingClientRect();
          return r.top - b.rect.top;
        });

        const backTop = backRects.length ? backRects[0] : b.headerBottom;

        let contactsHeight = 0;
        if (contacts) {
          contactsHeight = contacts.getBoundingClientRect().height;
        }

        const gap = contacts ? pxFromMm(2.5) : 0;
        const backLimit = b.limit - contactsHeight - gap;

        let remaining = 0;
        for (let i = k; i < n; i++) {
          remaining += spans[i];
        }

        return {
          k,
          frontFits: n === 0 || k > 0,
          backFits: backTop + remaining <= backLimit + 0.5
        };
      }

      // Верхний предел масштаба записей; шапка имеет собственный масштаб.
      const cssScale = parseFloat(
        getComputedStyle(document.documentElement).getPropertyValue('--afisha-entry-scale')
      ) || parseFloat(
        getComputedStyle(document.documentElement).getPropertyValue('--afisha-text-scale')
      );
      const maxScale = Number.isFinite(cssScale)
        ? Math.min(Math.max(cssScale, 0.6), 1.6)
        : 1.2;

      const scales = [];
      for (let s = maxScale; s >= 0.56; s -= 0.02) {
        scales.push(Math.round(s * 100) / 100);
      }
      if (scales[scales.length - 1] > 0.55) {
        scales.push(0.55);
      }

      let chosen = { scale: 1, k: 0, frontFits: n === 0, backFits: false };

      for (const scale of scales) {
        frontEntriesWrap.style.zoom = scale;
        backEntriesWrap.style.zoom = scale;
        void front.offsetHeight;

        const m = measure();
        chosen = { scale, ...m };

        if (m.frontFits && m.backFits) {
          break;
        }
      }

      const fits = chosen.frontFits && chosen.backFits;
      const k = Math.max(0, Math.min(chosen.k, n));

      frontEntriesWrap.style.zoom = chosen.scale;
      backEntriesWrap.style.zoom = chosen.scale;

      for (let i = n - 1; i >= k; i--) {
        frontEntries[i].remove();
      }

      for (let i = 0; i < k; i++) {
        backEntries[i].remove();
      }

      // Вторая половинка листа — точная копия готовой стороны.
      sheets.forEach(sheet => {
        const master = sheet.querySelector('.half[data-master]');
        const slot = sheet.querySelector('[data-copy-slot]');
        if (!master || !slot) return;

        const clone = master.cloneNode(true);
        clone.removeAttribute('data-master');
        slot.appendChild(clone);
      });

      document.documentElement.dataset.afishaEntries = String(n);
      document.documentElement.dataset.afishaFrontCount = String(k);
      document.documentElement.dataset.afishaScale = String(chosen.scale);
      document.documentElement.dataset.afishaOverflow = fits ? '0' : '1';

      // Сообщаем программе фактический масштаб, чтобы список размеров
      // мог показать реально применённый вариант.
      try {
        if (window.chrome && window.chrome.webview) {
          window.chrome.webview.postMessage({ type: 'afisha-scale', scale: chosen.scale });
        }
      } catch (_) {
        // сообщение необязательно
      }

      if (!fits) {
        const warning = document.querySelector('.booklet-warning');
        if (warning) warning.hidden = false;
      }
    } catch (error) {
      console.error('booklet pagination failed', error);
      document.documentElement.dataset.afishaOverflow = '1';

      // Показываем хотя бы неразделённый вариант, чтобы страница не осталась пустой.
      if (front && back) {
        try {
          const sheets = Array.from(document.querySelectorAll('.sheet'));
          sheets.forEach(sheet => {
            const master = sheet.querySelector('.half[data-master]');
            const slot = sheet.querySelector('[data-copy-slot]');
            if (master && slot && !slot.firstChild) {
              slot.appendChild(master.cloneNode(true));
            }
          });
        } catch (_) {
          // ignore
        }
      }
    } finally {
      finish();
    }
  }

  function start() {
    requestAnimationFrame(init);
  }

  if (document.readyState === 'complete') {
    start();
  } else {
    window.addEventListener('load', start);
  }

  // Страховка: если что-то пошло не так, не оставляем предпросмотр пустым.
  window.setTimeout(function () {
    if (document.documentElement.dataset.afishaReady !== '1') {
      finish();
    }
  }, 5000);
})();
