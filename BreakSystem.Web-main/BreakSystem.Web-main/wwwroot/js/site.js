(function () {
    'use strict';

    /* ── Confirmaciones con SweetAlert2 (con degradación a confirm nativo) ──
       Uso: añadir data-confirm="mensaje" a un <form> o a un <a>.
       Opcional: data-confirm-title, data-confirm-ok, data-confirm-danger="true". */
    (function initConfirmHelper() {
        function pedirConfirmacion(el, onOk) {
            var mensaje = el.getAttribute('data-confirm') || '¿Confirmar esta acción?';
            var titulo = el.getAttribute('data-confirm-title') || '¿Está seguro?';
            var okText = el.getAttribute('data-confirm-ok') || 'Sí, continuar';
            var danger = el.getAttribute('data-confirm-danger') === 'true';

            if (typeof Swal === 'undefined') {
                if (window.confirm(mensaje)) onOk();
                return;
            }

            Swal.fire({
                title: titulo,
                text: mensaje,
                icon: danger ? 'warning' : 'question',
                showCancelButton: true,
                confirmButtonText: okText,
                cancelButtonText: 'Cancelar',
                confirmButtonColor: danger ? '#dc3545' : '#2563eb',
                cancelButtonColor: '#6c757d',
                reverseButtons: true
            }).then(function (result) {
                if (result.isConfirmed) onOk();
            });
        }

        document.addEventListener('submit', function (e) {
            var form = e.target;
            if (!(form instanceof HTMLFormElement) || !form.hasAttribute('data-confirm')) return;
            if (form.dataset.confirmed === '1') return;

            e.preventDefault();
            pedirConfirmacion(form, function () {
                form.dataset.confirmed = '1';
                form.submit();
            });
        }, true);

        document.addEventListener('click', function (e) {
            var link = e.target.closest('a[data-confirm]');
            if (!link) return;

            e.preventDefault();
            pedirConfirmacion(link, function () {
                window.location.href = link.getAttribute('href');
            });
        });
    })();

    /* ── Conmutador de tema claro/oscuro (persistente en localStorage) ── */
    (function initThemeToggle() {
        var btn = document.getElementById('themeToggle');
        if (!btn) return;

        btn.addEventListener('click', function () {
            var actual = document.documentElement.getAttribute('data-bs-theme') || 'light';
            var siguiente = actual === 'dark' ? 'light' : 'dark';
            document.documentElement.setAttribute('data-bs-theme', siguiente);
            try { localStorage.setItem('bs-theme', siguiente); } catch (e) { /* sin almacenamiento */ }
        });
    })();

    /* ── Búsqueda instantánea: auto-envío con debounce de formularios [data-autosubmit] ──
       Mejora progresiva: si no hay JS, el botón "Filtrar" sigue funcionando igual. */
    (function initAutoSubmit() {
        var forms = document.querySelectorAll('form[data-autosubmit]');
        if (!forms.length) return;

        forms.forEach(function (form) {
            var delay = parseInt(form.getAttribute('data-autosubmit-delay'), 10);
            if (isNaN(delay)) delay = 500;
            var timer = null;

            function submitNow() {
                if (typeof form.requestSubmit === 'function') {
                    form.requestSubmit();
                } else {
                    form.submit();
                }
            }

            function scheduleSubmit() {
                if (timer) clearTimeout(timer);
                timer = setTimeout(submitNow, delay);
            }

            form.querySelectorAll('input, select').forEach(function (el) {
                if (el.type === 'submit' || el.type === 'button') return;
                if (el.tagName === 'SELECT') {
                    el.addEventListener('change', submitNow);
                } else {
                    el.addEventListener('input', scheduleSubmit);
                }
            });
        });
    })();

    function getAntiForgeryToken() {
        var input = document.querySelector('input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function postConAntiforgery(url) {
        var token = getAntiForgeryToken();
        var body = new URLSearchParams();
        body.append('__RequestVerificationToken', token);

        return fetch(url, {
            method: 'POST',
            credentials: 'same-origin',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded',
                'RequestVerificationToken': token,
                'X-Requested-With': 'XMLHttpRequest'
            },
            body: body.toString()
        });
    }

    /* ── Notificaciones ── */
    var notifBadge = document.getElementById('notifBadge');
    var notifList = document.getElementById('notifList');
    var notifMarkAll = document.getElementById('notifMarkAll');
    var notifPollMs = 300000;
    var notifFallbackPollMs = 30000;

    function escapeHtml(text) {
        var div = document.createElement('div');
        div.textContent = text || '';
        return div.innerHTML;
    }

    var notifUltimoConteo = 0;

    function renderNotificaciones(data) {
        if (!notifBadge || !notifList) return;

        var count = data.noLeidas || 0;
        if (count > notifUltimoConteo) {
            notifBadge.classList.remove('site-notif-badge--pulse');
            void notifBadge.offsetWidth;
            notifBadge.classList.add('site-notif-badge--pulse');
        }
        notifUltimoConteo = count;

        notifBadge.textContent = count > 99 ? '99+' : String(count);
        notifBadge.hidden = count === 0;

        if (!data.items || data.items.length === 0) {
            notifList.innerHTML = '<div class="site-notif-empty text-secondary small">Sin notificaciones nuevas</div>';
            return;
        }

        notifList.innerHTML = data.items.map(function (item) {
            var href = item.enlace || '#';
            return '<a href="' + escapeHtml(href) + '" class="site-notif-item site-notif-item--unread" data-notif-id="' + item.id + '">' +
                '<div class="site-notif-item__title">' + escapeHtml(item.titulo) + '</div>' +
                '<div class="site-notif-item__msg">' + escapeHtml(item.mensaje) + '</div>' +
                '<div class="site-notif-item__time">' + escapeHtml(item.tiempoRelativo) + '</div>' +
                '</a>';
        }).join('');
    }

    function loadNotificaciones() {
        if (!notifList) return;

        return fetch('/Notificaciones/Resumen', { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
            .then(function (r) { return r.ok ? r.json() : null; })
            .then(function (data) { if (data) renderNotificaciones(data); });
    }

    function marcarLeida(id) {
        return postConAntiforgery('/Notificaciones/MarcarLeida/' + id);
    }

    if (notifList) {
        notifList.addEventListener('click', function (e) {
            var link = e.target.closest('[data-notif-id]');
            if (!link) return;

            var id = link.getAttribute('data-notif-id');
            if (!id) return;

            e.preventDefault();
            var destino = link.getAttribute('href') || '/';

            marcarLeida(id)
                .then(function (r) {
                    if (r.ok) {
                        return loadNotificaciones().then(function () {
                            if (destino && destino !== '#') {
                                window.location.href = destino;
                            }
                        });
                    }
                    if (destino && destino !== '#') {
                        window.location.href = destino;
                    }
                })
                .catch(function () {
                    if (destino && destino !== '#') {
                        window.location.href = destino;
                    }
                });
        });

        function iniciarPolling(intervalo) {
            setInterval(loadNotificaciones, intervalo);
        }

        loadNotificaciones();

        if (typeof signalR !== 'undefined') {
            var hub = new signalR.HubConnectionBuilder()
                .withUrl('/hubs/notifications', { withCredentials: true })
                .withAutomaticReconnect()
                .build();

            hub.on('notificationsUpdated', function () {
                loadNotificaciones();
            });

            hub.start()
                .then(function () {
                    iniciarPolling(notifPollMs);
                })
                .catch(function () {
                    iniciarPolling(notifFallbackPollMs);
                });
        } else {
            iniciarPolling(notifFallbackPollMs);
        }
    }

    if (notifMarkAll) {
        notifMarkAll.addEventListener('click', function (e) {
            e.preventDefault();
            e.stopPropagation();

            postConAntiforgery('/Notificaciones/MarcarTodasLeidas')
                .then(function (r) {
                    if (r.ok) {
                        return loadNotificaciones();
                    }
                })
                .catch(function () { /* silencioso */ });
        });
    }

})();
