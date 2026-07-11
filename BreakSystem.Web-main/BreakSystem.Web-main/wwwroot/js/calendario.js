(function () {
    'use strict';

    var calendarioCeldaSeleccionada = null;
    var calendarioColoresPorTipo = {
        Recordatorio: '#7c3aed',
        Reunion: '#0891b2',
        Plazo: '#dc2626',
        Otro: '#475569'
    };

    function escapeHtml(text) {
        var div = document.createElement('div');
        div.textContent = text || '';
        return div.innerHTML;
    }

    function calendarioCargarEventos() {
        var el = document.getElementById('calendario-eventos-data');
        if (!el) return [];
        try {
            return JSON.parse(el.textContent || '[]');
        } catch (e) {
            return [];
        }
    }

    function calendarioFechaClave(ev) {
        var f = ev.fecha || ev.Fecha || '';
        if (typeof f !== 'string') return '';
        return f.length >= 10 ? f.substring(0, 10) : f;
    }

    function calendarioEventosDelDia(fecha) {
        var eventos = window.calendarioEventos || [];
        return eventos.filter(function (ev) { return calendarioFechaClave(ev) === fecha; });
    }

    function calendarioMarcarSeleccion(cell) {
        if (calendarioCeldaSeleccionada) {
            calendarioCeldaSeleccionada.classList.remove('calendario-grid__cell--seleccionado');
            calendarioCeldaSeleccionada.setAttribute('aria-selected', 'false');
        }
        calendarioCeldaSeleccionada = cell;
        if (cell) {
            cell.classList.add('calendario-grid__cell--seleccionado');
            cell.setAttribute('aria-selected', 'true');
        }
    }

    function calendarioMarcarColorActivo(hex) {
        var normalizado = (hex || '').toLowerCase();
        document.querySelectorAll('.calendario-color-picker__swatch').forEach(function (btn) {
            var c = (btn.getAttribute('data-color') || '').toLowerCase();
            btn.classList.toggle('calendario-color-picker__swatch--activo', c === normalizado);
            btn.setAttribute('aria-pressed', c === normalizado ? 'true' : 'false');
        });
    }

    function calendarioRellenarFechaFormulario(fecha) {
        var input = document.querySelector('input[name="NuevoEvento.Fecha"]');
        if (!input || !fecha) return;
        if (input._flatpickr) {
            input._flatpickr.setDate(fecha, true);
        } else {
            input.value = fecha;
        }
    }

    function calendarioMostrarDia(fecha, cell) {
        var calendarioDetalle = document.getElementById('calendarioDetalle');
        var calendarioDetalleTitulo = document.getElementById('calendarioDetalleTitulo');
        var calendarioDetalleLista = document.getElementById('calendarioDetalleLista');
        if (!calendarioDetalle || !calendarioDetalleLista || !calendarioDetalleTitulo || !fecha) return;

        if (cell) calendarioMarcarSeleccion(cell);
        calendarioRellenarFechaFormulario(fecha);

        var items = calendarioEventosDelDia(fecha);
        var partes = fecha.split('-');
        calendarioDetalleTitulo.textContent = 'Eventos · ' + partes[2] + '/' + partes[1] + '/' + partes[0];

        if (items.length === 0) {
            calendarioDetalleLista.innerHTML = '<li class="text-secondary small mb-0">No hay eventos registrados para este día.</li>';
        } else {
            calendarioDetalleLista.innerHTML = items.map(function (ev) {
                var titulo = ev.titulo || ev.Titulo || '';
                var tipo = ev.tipo || ev.Tipo || '';
                var color = ev.color || ev.Color || '#7c3aed';
                var descripcion = (ev.descripcion || ev.Descripcion || '').trim();
                var hora = ev.hora || ev.Hora || '';
                var idExp = ev.idExpediente != null ? ev.idExpediente : ev.IdExpediente;
                var codigo = ev.codigoExpediente || ev.CodigoExpediente || '';
                var link = idExp
                    ? '<a href="/Expedientes/Details/' + idExp + '" class="small ms-1">'
                        + escapeHtml(codigo ? 'Ver ' + codigo : 'Ver expediente') + '</a>'
                    : '';
                var meta = tipo ? '<div class="calendario-detalle-item__meta">' + escapeHtml(tipo) +
                    (hora ? ' · ' + escapeHtml(hora) : '') + '</div>' : '';
                var esPersonal = ev.esPersonal === true || ev.EsPersonal === true;
                var idEvento = ev.idEvento != null ? ev.idEvento : ev.IdEvento;
                var editLink = (esPersonal && idEvento)
                    ? ' <a href="/Calendario/EditarEvento/' + idEvento + '?anio=' + encodeURIComponent(partes[0]) + '&mes=' + encodeURIComponent(partes[1]) + '" class="small ms-1">Editar</a>'
                    : '';
                var cuerpo = '';
                if (descripcion) {
                    cuerpo = '<div class="calendario-detalle-item__descripcion">' + escapeHtml(descripcion) + '</div>';
                } else if (esPersonal) {
                    cuerpo = '<div class="calendario-detalle-item__descripcion text-secondary">Sin descripción adicional.</div>';
                }

                return '<li class="calendario-detalle-item">' +
                    '<span class="calendario-detalle-item__chip" style="background:' + escapeHtml(color) + '"></span>' +
                    '<div class="calendario-detalle-item__body">' +
                    '<div class="calendario-detalle-item__titulo">' + escapeHtml(titulo) + link + editLink + '</div>' +
                    meta + cuerpo +
                    '</div></li>';
            }).join('');
        }

        calendarioDetalle.removeAttribute('hidden');
        calendarioDetalle.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    }

    function initCalendarioGrid() {
        var grid = document.querySelector('.calendario-grid');
        if (!grid || grid.getAttribute('data-calendario-init') === '1') return;
        grid.setAttribute('data-calendario-init', '1');

        document.querySelectorAll('.calendario-grid__cell[data-fecha]').forEach(function (cell) {
            cell.setAttribute('aria-selected', 'false');
            cell.addEventListener('click', function () {
                calendarioMostrarDia(cell.getAttribute('data-fecha'), cell);
            });
            cell.addEventListener('keydown', function (e) {
                if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    calendarioMostrarDia(cell.getAttribute('data-fecha'), cell);
                }
            });
        });

        var hoyCell = document.querySelector('.calendario-grid__cell--hoy[data-fecha]');
        var inicial = hoyCell || document.querySelector('.calendario-grid__cell--con-eventos[data-fecha]');
        if (inicial) {
            calendarioMostrarDia(inicial.getAttribute('data-fecha'), inicial);
        }
    }

    function initCalendarioColorPicker() {
        var tipoSelect = document.getElementById('nuevoEventoTipo');
        var colorInput = document.getElementById('nuevoEventoColor');
        if (!colorInput) return;

        calendarioMarcarColorActivo(colorInput.value);

        if (tipoSelect) {
            tipoSelect.addEventListener('change', function () {
                var c = calendarioColoresPorTipo[tipoSelect.value];
                if (c) {
                    colorInput.value = c;
                    calendarioMarcarColorActivo(c);
                }
            });
        }

        colorInput.addEventListener('input', function () {
            calendarioMarcarColorActivo(colorInput.value);
        });

        document.querySelectorAll('.calendario-color-picker__swatch').forEach(function (btn) {
            btn.addEventListener('click', function () {
                var c = btn.getAttribute('data-color');
                if (!c) return;
                colorInput.value = c;
                calendarioMarcarColorActivo(c);
            });
        });
    }

    function initCalendarioPickers() {
        if (typeof flatpickr === 'undefined') return;

        var locale = (flatpickr.l10ns && flatpickr.l10ns.es) ? flatpickr.l10ns.es : 'default';
        var fechaInput = document.querySelector('.calendario-picker-fecha');
        var horaInput = document.querySelector('.calendario-picker-hora');

        if (fechaInput) {
            flatpickr(fechaInput, {
                locale: locale,
                dateFormat: 'Y-m-d',
                altInput: true,
                altFormat: 'd/m/Y',
                altInputClass: 'form-control',
                allowInput: false,
                disableMobile: true,
                monthSelectorType: 'static',
                animate: true,
                wrap: false
            });
            var altFecha = fechaInput.nextElementSibling;
            if (altFecha && altFecha.classList.contains('form-control')) {
                altFecha.classList.add('calendario-picker-fecha-alt');
                var wrap = fechaInput.closest('.calendario-picker-wrap');
                if (wrap) {
                    fechaInput.style.display = 'none';
                    wrap.appendChild(altFecha);
                }
            }
        }

        if (horaInput) {
            flatpickr(horaInput, {
                locale: locale,
                enableTime: true,
                noCalendar: true,
                dateFormat: 'H:i',
                time_24hr: true,
                allowInput: false,
                disableMobile: true,
                minuteIncrement: 5
            });
        }
    }

    function initCalendarioPage() {
        if (!document.querySelector('.calendario-page')) return;
        window.calendarioEventos = calendarioCargarEventos();
        initCalendarioGrid();
        initCalendarioColorPicker();
        initCalendarioPickers();
    }

    window.initCalendario = initCalendarioPage;

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initCalendarioPage);
    } else {
        initCalendarioPage();
    }
})();
