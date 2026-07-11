(function () {
    'use strict';

    function pick(obj, camel, pascal) {
        if (!obj) return undefined;
        if (obj[camel] !== undefined && obj[camel] !== null) return obj[camel];
        return obj[pascal];
    }

    function severityClass(s) {
        if (s === 'alta') return 'alert-danger';
        if (s === 'media') return 'alert-warning';
        return 'alert-info';
    }

    function severityLabel(s) {
        if (s === 'alta') return 'Prioridad alta';
        if (s === 'media') return 'Revisar';
        return 'Información';
    }

    function esc(t) {
        var d = document.createElement('div');
        d.textContent = t || '';
        return d.innerHTML;
    }

    function renderInsights(data) {
        var resumen = pick(data, 'resumen', 'Resumen') || '';
        document.getElementById('aiSummary').textContent = resumen;

        var alerts = document.getElementById('aiAlerts');
        alerts.innerHTML = '';
        var alertas = pick(data, 'alertas', 'Alertas') || [];
        alertas.forEach(function (a) {
            var severidad = pick(a, 'severidad', 'Severidad') || 'info';
            var titulo = pick(a, 'titulo', 'Titulo') || '';
            var detalle = pick(a, 'detalle', 'Detalle') || '';
            var enlace = pick(a, 'enlace', 'Enlace');
            var div = document.createElement('div');
            div.className = 'alert ' + severityClass(severidad) + ' border-0 mb-0 py-2';
            var link = enlace
                ? ' <a class="alert-link small" href="' + esc(enlace) + '">Ver detalle</a>'
                : '';
            div.innerHTML =
                '<div class="d-flex justify-content-between align-items-start gap-2">' +
                '<div><div class="fw-semibold small">' + esc(titulo) + '</div>' +
                '<div class="small">' + esc(detalle) + link + '</div></div>' +
                '<span class="badge text-bg-light border flex-shrink-0">' + severityLabel(severidad) + '</span>' +
                '</div>';
            alerts.appendChild(div);
        });

        var trend = document.getElementById('aiTrend');
        var labels = document.getElementById('aiTrendLabels');
        trend.innerHTML = '';
        labels.innerHTML = '';
        var meses = pick(data, 'tendencia', 'Tendencia') || [];
        var totales = meses.map(function (m) { return Number(pick(m, 'total', 'Total')) || 0; });
        var max = Math.max.apply(null, totales.concat([1]));
        meses.forEach(function (m) {
            var total = Number(pick(m, 'total', 'Total')) || 0;
            var cantidad = Number(pick(m, 'cantidad', 'Cantidad')) || 0;
            var mes = pick(m, 'mes', 'Mes') || '';
            var col = document.createElement('div');
            col.className = 'flex-fill bg-primary bg-opacity-75 rounded-top';
            var pct = Math.max(4, Math.round((total / max) * 100));
            col.style.height = pct + '%';
            col.title = mes + ': S/ ' + total.toLocaleString('es-PE', { minimumFractionDigits: 2 }) + ' (' + cantidad + ' pagos)';
            trend.appendChild(col);

            var lbl = document.createElement('div');
            lbl.className = 'flex-fill text-center text-truncate';
            lbl.style.fontSize = '0.65rem';
            lbl.textContent = mes.split(' ')[0];
            labels.appendChild(lbl);
        });

        var generadoEn = pick(data, 'generadoEn', 'GeneradoEn');
        var fecha = generadoEn ? new Date(generadoEn) : new Date();
        document.getElementById('aiTimestamp').textContent =
            'Análisis generado el ' + fecha.toLocaleString('es-PE') +
            ' · Basado en reglas del sistema sobre los pagos visibles para su cuenta.';
    }

    function initPagosInsights(insightsUrl) {
        var btn = document.getElementById('aiAnalyzeBtn');
        var loading = document.getElementById('aiLoading');
        var resultBox = document.getElementById('aiResult');
        if (!btn || !loading || !resultBox) return;

        btn.addEventListener('click', function () {
            loading.hidden = false;
            resultBox.hidden = true;
            btn.disabled = true;

            fetch(insightsUrl, {
                credentials: 'same-origin',
                headers: { 'Accept': 'application/json' }
            })
                .then(function (r) {
                    if (!r.ok) throw new Error('HTTP ' + r.status);
                    return r.json();
                })
                .then(function (data) {
                    renderInsights(data);
                    loading.hidden = true;
                    resultBox.hidden = false;
                    btn.disabled = false;
                    btn.textContent = 'Actualizar análisis';
                })
                .catch(function () {
                    loading.hidden = true;
                    resultBox.hidden = false;
                    btn.disabled = false;
                    document.getElementById('aiSummary').textContent =
                        'No se pudo actualizar el análisis. Recargue la página e intente de nuevo.';
                    document.getElementById('aiAlerts').innerHTML = '';
                    document.getElementById('aiTrend').innerHTML = '';
                    document.getElementById('aiTrendLabels').innerHTML = '';
                    document.getElementById('aiTimestamp').textContent = '';
                    if (window.Swal) {
                        Swal.fire('Error', 'No se pudo generar el análisis. Intente nuevamente.', 'error');
                    }
                });
        });
    }

    window.BreakSystemPagos = {
        renderInsights: renderInsights,
        initPagosInsights: initPagosInsights
    };
})();
