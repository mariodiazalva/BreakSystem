(function () {
    function parseJson(el, attr) {
        var raw = el.getAttribute(attr);
        if (!raw) return [];
        try {
            return JSON.parse(raw);
        } catch (e) {
            return [];
        }
    }

    function initDashboardCharts() {
        if (typeof Chart === 'undefined') return;

        var palette = ['#2563eb', '#0ea5e9', '#7c3aed', '#f59e0b', '#10b981', '#ef4444', '#64748b'];

        var elMeses = document.getElementById('chartMeses');
        if (elMeses) {
            var mesesLabels = parseJson(elMeses, 'data-labels');
            var mesesData = parseJson(elMeses, 'data-values');
            new Chart(elMeses, {
                type: 'bar',
                data: {
                    labels: mesesLabels,
                    datasets: [{
                        label: 'Expedientes',
                        data: mesesData,
                        backgroundColor: '#2563eb',
                        borderRadius: 6
                    }]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    plugins: { legend: { display: false } },
                    scales: { y: { beginAtZero: true, ticks: { precision: 0 } } }
                }
            });
        }

        var elEstados = document.getElementById('chartEstados');
        if (elEstados) {
            var estadosLabels = parseJson(elEstados, 'data-labels');
            var estadosData = parseJson(elEstados, 'data-values');
            new Chart(elEstados, {
                type: 'doughnut',
                data: {
                    labels: estadosLabels,
                    datasets: [{
                        data: estadosData,
                        backgroundColor: palette,
                        borderWidth: 2,
                        borderColor: '#fff'
                    }]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    cutout: '52%',
                    plugins: { legend: { position: 'bottom' } }
                }
            });
        }
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initDashboardCharts);
    } else {
        initDashboardCharts();
    }
})();
