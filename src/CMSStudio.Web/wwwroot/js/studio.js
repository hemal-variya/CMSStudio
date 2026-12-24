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
      if (!targetSel) return;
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

    // Built-in Zero-Dependency WYSIWYG Rich-Text Editor (works offline, light & dark mode)
    document.querySelectorAll('[data-wysiwyg]').forEach(container => {
      const sel = container.getAttribute('data-wysiwyg');
      const textarea = document.querySelector(sel);
      if (!textarea) return;

      const wrapper = document.createElement('div');
      wrapper.className = 'studio-wysiwyg border rounded-2 overflow-hidden bg-body';

      const toolbar = document.createElement('div');
      toolbar.className = 'd-flex flex-wrap gap-1 p-2 border-bottom bg-body-tertiary';
      const buttons = [
        { cmd: 'bold', icon: 'bi-type-bold', title: 'Bold' },
        { cmd: 'italic', icon: 'bi-type-italic', title: 'Italic' },
        { cmd: 'underline', icon: 'bi-type-underline', title: 'Underline' },
        { cmd: 'strikethrough', icon: 'bi-type-strikethrough', title: 'Strikethrough' },
        { cmd: 'formatBlock', val: 'H2', label: 'H2', title: 'Heading 2' },
        { cmd: 'formatBlock', val: 'H3', label: 'H3', title: 'Heading 3' },
        { cmd: 'formatBlock', val: 'P', label: 'P', title: 'Paragraph' },
        { cmd: 'insertUnorderedList', icon: 'bi-list-ul', title: 'Bullet list' },
        { cmd: 'insertOrderedList', icon: 'bi-list-ol', title: 'Numbered list' },
        { cmd: 'formatBlock', val: 'BLOCKQUOTE', icon: 'bi-quote', title: 'Quote' },
        { cmd: 'createLink', icon: 'bi-link-45deg', title: 'Insert link' },
        { cmd: 'removeFormat', icon: 'bi-eraser', title: 'Clear formatting' }
      ];

      const editor = document.createElement('div');
      editor.contentEditable = 'true';
      editor.className = 'p-3 focus-ring-0';
      editor.style.minHeight = '280px';
      editor.style.outline = 'none';
      editor.style.maxHeight = '520px';
      editor.style.overflowY = 'auto';
      editor.innerHTML = textarea.value || '';

      buttons.forEach(b => {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'btn btn-sm btn-outline-secondary py-0 px-2';
        btn.title = b.title;
        btn.innerHTML = b.icon ? `<i class="bi ${b.icon}"></i>` : `<span class="fw-bold small">${b.label}</span>`;
        btn.addEventListener('mousedown', e => e.preventDefault());
        btn.addEventListener('click', () => {
          editor.focus();
          if (b.cmd === 'createLink') {
            const url = window.prompt('Enter URL (https://...)');
            if (url) document.execCommand('createLink', false, url);
          } else {
            document.execCommand(b.cmd, false, b.val || null);
          }
          textarea.value = editor.innerHTML;
        });
        toolbar.appendChild(btn);
      });

      wrapper.appendChild(toolbar);
      wrapper.appendChild(editor);
      container.replaceWith(wrapper);

      editor.addEventListener('input', () => {
        textarea.value = editor.innerHTML;
      });

      const form = textarea.closest('form');
      if (form) {
        form.addEventListener('submit', () => {
          if (textarea.classList.contains('d-none')) {
            textarea.value = editor.innerHTML;
          }
        });
      }

      document.querySelectorAll(`[data-toggle-source="${sel}"]`).forEach(btn => {
        btn.addEventListener('click', () => {
          const showingSource = !textarea.classList.contains('d-none');
          if (showingSource) {
            editor.innerHTML = textarea.value;
            textarea.classList.add('d-none');
            wrapper.classList.remove('d-none');
          } else {
            textarea.value = editor.innerHTML;
            textarea.classList.remove('d-none');
            wrapper.classList.add('d-none');
          }
        });
      });
    });

    // Conditional Field Rule Builder serialization (Module Builder modal)
    const condField = document.getElementById('condFieldSelect');
    const condOp = document.getElementById('condOpSelect');
    const condVal = document.getElementById('condValInput');
    const condJson = document.getElementById('condJsonInput');
    if (condField && condOp && condVal && condJson) {
      const syncCond = () => {
        if (!condField.value) {
          condJson.value = '';
        } else {
          condJson.value = JSON.stringify({
            field: condField.value,
            operator: condOp.value,
            value: condVal.value
          });
        }
      };
      [condField, condOp, condVal].forEach(el => el.addEventListener('input', syncCond));
      [condField, condOp].forEach(el => el.addEventListener('change', syncCond));
    }

    // Live Conditional Field Visibility evaluator (Dynamic Create/Edit forms)
    const condContainers = Array.from(document.querySelectorAll('[data-cond-field]'))
      .filter(el => el.getAttribute('data-cond-field'));
    if (condContainers.length > 0) {
      const evaluateCondition = (wrapper) => {
        const fieldName = wrapper.getAttribute('data-cond-field');
        const op = (wrapper.getAttribute('data-cond-op') || 'Equals').toLowerCase();
        const expected = (wrapper.getAttribute('data-cond-val') || '').toLowerCase();
        const src = document.querySelector(`[name="${fieldName}"]`);
        let actual = '';
        if (src) {
          if (src.type === 'checkbox') actual = src.checked ? 'true' : 'false';
          else actual = (src.value || '').trim().toLowerCase();
        }
        let show = true;
        if (op === 'equals') show = actual === expected;
        else if (op === 'notequals') show = actual !== expected;
        else if (op === 'contains') show = actual.includes(expected);
        else if (op === 'isnotempty') show = actual.length > 0;

        wrapper.classList.toggle('d-none', !show);
        wrapper.querySelectorAll('input, select, textarea').forEach(inp => {
          if (!show && inp.hasAttribute('required')) {
            inp.dataset.wasRequired = 'true';
            inp.removeAttribute('required');
          } else if (show && inp.dataset.wasRequired === 'true') {
            inp.setAttribute('required', 'required');
          }
        });
      };

      const runAll = () => condContainers.forEach(evaluateCondition);
      document.addEventListener('change', runAll);
      document.addEventListener('input', runAll);
      runAll();
    }

    // Drag & Drop Custom Dashboard Widget Reordering
    const widgetGrid = document.querySelector('[data-sortable-widgets]');
    if (widgetGrid) {
      let draggedCard = null;
      widgetGrid.querySelectorAll('[data-widget-id]').forEach(card => {
        card.addEventListener('dragstart', () => {
          draggedCard = card;
          card.classList.add('opacity-50');
        });
        card.addEventListener('dragend', async () => {
          card.classList.remove('opacity-50');
          draggedCard = null;
          const url = widgetGrid.getAttribute('data-reorder-url');
          const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
          const ids = Array.from(widgetGrid.querySelectorAll('[data-widget-id]')).map(el => el.getAttribute('data-widget-id'));
          if (url && ids.length > 0) {
            try {
              await fetch(url, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token || '' },
                body: JSON.stringify(ids)
              });
            } catch (e) { console.error('Widget reorder failed', e); }
          }
        });
        card.addEventListener('dragover', e => {
          e.preventDefault();
          if (!draggedCard || draggedCard === card) return;
          const rect = card.getBoundingClientRect();
          const after = (e.clientX - rect.left) > (rect.width / 2);
          card.parentNode.insertBefore(draggedCard, after ? card.nextSibling : card);
        });
      });
    }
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
