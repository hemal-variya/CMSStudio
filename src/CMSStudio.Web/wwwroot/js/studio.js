// CMS Studio UI Helpers
(() => {
  const html = document.documentElement;
  const savedTheme = localStorage.getItem('studio-theme');
  if (savedTheme === 'dark' || savedTheme === 'light') {
    html.setAttribute('data-bs-theme', savedTheme);
  }

  document.addEventListener('DOMContentLoaded', () => {
    // Theme toggle
    document.querySelectorAll('[data-studio-theme-toggle]').forEach(btn => {
      btn.addEventListener('click', () => {
        const next = html.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
        html.setAttribute('data-bs-theme', next);
        localStorage.setItem('studio-theme', next);
        updateThemeIcon();
      });
    });
    updateThemeIcon();

    // Sidebar toggle
    const sidebarToggles = document.querySelectorAll('[data-studio-sidebar-toggle]');
    if (localStorage.getItem('studio-sidebar-collapsed') === 'true' && window.innerWidth >= 992) {
      document.body.classList.add('sidebar-collapsed');
    }
    sidebarToggles.forEach(btn => {
      btn.addEventListener('click', () => {
        if (window.innerWidth < 992) {
          document.body.classList.toggle('mobile-sidebar-open');
        } else {
          const collapsed = document.body.classList.toggle('sidebar-collapsed');
          localStorage.setItem('studio-sidebar-collapsed', String(collapsed));
        }
      });
    });
    const backdrop = document.querySelector('.studio-backdrop');
    if (backdrop) {
      backdrop.addEventListener('click', () => document.body.classList.remove('mobile-sidebar-open'));
    }

    // Auto-slug generator
    document.querySelectorAll('[data-slug-source]').forEach(src => {
      const targetSel = src.getAttribute('data-slug-source');
      const target = document.querySelector(targetSel);
      if (!target) return;
      src.addEventListener('input', () => {
        if (target.dataset.touched === 'true') return;
        target.value = src.value
          .toLowerCase()
          .trim()
          .replace(/[^a-z0-9\s-]/g, '')
          .replace(/[\s-]+/g, '-')
          .replace(/^-|-$/g, '');
      });
      target.addEventListener('input', () => { target.dataset.touched = 'true'; });
    });

    // Confirmation dialog for destructive forms
    document.querySelectorAll('form[data-confirm]').forEach(form => {
      form.addEventListener('submit', e => {
        const msg = form.getAttribute('data-confirm') || 'Are you sure you want to delete this item?';
        if (!window.confirm(msg)) {
          e.preventDefault();
        }
      });
    });

    // Bulk select checkboxes
    const checkAll = document.querySelector('[data-check-all]');
    if (checkAll) {
      checkAll.addEventListener('change', () => {
        document.querySelectorAll('[data-row-check]').forEach(cb => cb.checked = checkAll.checked);
        updateBulkBar();
      });
    }
    document.querySelectorAll('[data-row-check]').forEach(cb => {
      cb.addEventListener('change', updateBulkBar);
    });

    // Drag & Drop Field Reordering
    const list = document.querySelector('[data-sortable-fields]');
    if (list) {
      let dragged = null;
      list.querySelectorAll('.field-drag-item').forEach(item => {
        item.addEventListener('dragstart', () => {
          dragged = item;
          item.classList.add('dragging');
        });
        item.addEventListener('dragend', () => {
          item.classList.remove('dragging');
          dragged = null;
          persistFieldOrder(list);
        });
        item.addEventListener('dragover', e => {
          e.preventDefault();
          if (!dragged || dragged === item) return;
          const rect = item.getBoundingClientRect();
          const after = (e.clientY - rect.top) > (rect.height / 2);
          item.parentNode.insertBefore(dragged, after ? item.nextSibling : item);
        });
      });
    }

    // Auto-show Bootstrap toasts
    document.querySelectorAll('.toast').forEach(el => {
      if (window.bootstrap?.Toast) {
        new bootstrap.Toast(el, { delay: 4500 }).show();
      }
    });
  });

  function updateThemeIcon() {
    const isDark = html.getAttribute('data-bs-theme') === 'dark';
    document.querySelectorAll('[data-studio-theme-icon]').forEach(ic => {
      ic.className = isDark ? 'bi bi-sun' : 'bi bi-moon-stars';
    });
  }

  function updateBulkBar() {
    const bar = document.querySelector('[data-bulk-bar]');
    const countEl = document.querySelector('[data-bulk-count]');
    const checked = document.querySelectorAll('[data-row-check]:checked');
    if (bar) bar.classList.toggle('d-none', checked.length === 0);
    if (countEl) countEl.textContent = checked.length;
  }

  async function persistFieldOrder(list) {
    const url = list.getAttribute('data-reorder-url');
    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
    if (!url) return;
    const ids = Array.from(list.querySelectorAll('.field-drag-item')).map(el => el.getAttribute('data-field-id'));
    try {
      await fetch(url, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'RequestVerificationToken': token || ''
        },
        body: JSON.stringify(ids)
      });
    } catch (err) {
      console.error('Failed saving field order', err);
    }
  }
})();
