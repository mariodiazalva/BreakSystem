(function () {
    'use strict';

    function pick(obj, camel, pascal) {
        if (!obj) return undefined;
        if (obj[camel] !== undefined && obj[camel] !== null) return obj[camel];
        return obj[pascal];
    }

    function escapeHtml(text) {
        var div = document.createElement('div');
        div.textContent = text == null ? '' : String(text);
        return div.innerHTML;
    }

    async function extractOcr(file, tipoDocumento) {
        const form = new FormData();
        form.append('archivo', file);
        if (tipoDocumento) {
            form.append('tipoDocumento', tipoDocumento);
        }

        const response = await fetch('/api/Ai/ocr/extract', {
            method: 'POST',
            body: form,
            credentials: 'same-origin'
        });

        return response.json();
    }

    async function analyzeDocument(file, tipoDocumento) {
        const form = new FormData();
        form.append('archivo', file);
        if (tipoDocumento) {
            form.append('tipoDocumento', tipoDocumento);
        }

        const response = await fetch('/api/Ai/documentos/analizar', {
            method: 'POST',
            body: form,
            credentials: 'same-origin'
        });

        return response.json();
    }

    function renderSeccionesHtml(secciones) {
        if (!Array.isArray(secciones) || secciones.length === 0) return '';

        return secciones.map(function (seccion) {
            var titulo = pick(seccion, 'titulo', 'Titulo') || 'Detalle';
            var items = pick(seccion, 'items', 'Items') || [];
            if (!items.length) return '';

            var tieneValores = items.some(function (item) {
                return !!(pick(item, 'valor', 'Valor') || '').trim();
            });

            if (tieneValores) {
                var filas = items.map(function (item) {
                    var etiqueta = pick(item, 'etiqueta', 'Etiqueta') || '';
                    var valor = pick(item, 'valor', 'Valor') || '—';
                    return '<tr><td class="ai-analisis-tabla__label">' + escapeHtml(etiqueta) + '</td>' +
                        '<td class="ai-analisis-tabla__valor text-end fw-semibold">' + escapeHtml(valor) + '</td></tr>';
                }).join('');

                return '<div class="ai-analisis-seccion">' +
                    '<h4 class="ai-analisis-seccion__titulo">' + escapeHtml(titulo) + '</h4>' +
                    '<table class="table table-sm table-borderless ai-analisis-tabla mb-0"><tbody>' + filas + '</tbody></table>' +
                    '</div>';
            }

            var lista = items.map(function (item) {
                var etiqueta = pick(item, 'etiqueta', 'Etiqueta') || '';
                return '<li>' + escapeHtml(etiqueta) + '</li>';
            }).join('');

            return '<div class="ai-analisis-seccion">' +
                '<h4 class="ai-analisis-seccion__titulo">' + escapeHtml(titulo) + '</h4>' +
                '<ul class="small mb-0 ps-3">' + lista + '</ul></div>';
        }).join('');
    }

    function renderResumenTextoHtml(resumen) {
        if (!resumen) return '';
        return '<div class="ai-analisis-resumen-texto small">' +
            escapeHtml(resumen).replace(/\n/g, '<br>') +
            '</div>';
    }

    function renderAnalysisPanel(container, data) {
        if (!container) return;
        container.classList.remove('d-none');

        const exito = pick(data, 'exito', 'Exito');
        if (!exito) {
            container.innerHTML = '<div class="alert alert-warning border-0 small mb-0">' +
                escapeHtml(pick(data, 'error', 'Error') || 'No se pudo analizar el documento.') + '</div>';
            return;
        }

        const datos = pick(data, 'datosExtraidos', 'DatosExtraidos') || pick(data, 'datos', 'Datos') || {};
        const tipo = pick(data, 'tipoClasificado', 'TipoClasificado')
            || pick(datos, 'tipoDocumentoDetectado', 'TipoDocumentoDetectado');
        let resumen = (pick(data, 'resumen', 'Resumen') || '').trim();
        const textoCrudo = (pick(datos, 'textoCrudo', 'TextoCrudo') || '').trim();
        const confianza = pick(datos, 'confianza', 'Confianza');
        const usaExterno = pick(data, 'usaProveedorExterno', 'UsaProveedorExterno') === true;
        const secciones = pick(data, 'secciones', 'Secciones') || [];

        const campos = [];
        const nombres = pick(datos, 'nombresCompletos', 'NombresCompletos');
        const dni = pick(datos, 'dni', 'Dni');
        const fechaNac = pick(datos, 'fechaNacimiento', 'FechaNacimiento');
        const fechaMat = pick(datos, 'fechaMatrimonio', 'FechaMatrimonio');
        const direccion = pick(datos, 'direccion', 'Direccion');

        if (nombres) campos.push('<li>Nombres: ' + escapeHtml(nombres) + '</li>');
        if (dni) campos.push('<li>DNI: ' + escapeHtml(dni) + '</li>');
        if (fechaNac) campos.push('<li>Nacimiento: ' + escapeHtml(formatDate(fechaNac)) + '</li>');
        if (fechaMat) campos.push('<li>Matrimonio: ' + escapeHtml(formatDate(fechaMat)) + '</li>');
        if (direccion) campos.push('<li>Dirección: ' + escapeHtml(direccion) + '</li>');

        let html = '<div class="alert alert-success border-0 small mb-3">' +
            '<strong>Análisis completado</strong>' +
            (tipo ? ' · Tipo: ' + escapeHtml(tipo) : '') +
            (typeof confianza === 'number' && confianza > 0
                ? ' · Confianza OCR: ' + Math.round(confianza) + '%'
                : '') +
            (usaExterno ? ' · OpenAI' : ' · IA local') +
            '</div>';

        var seccionesHtml = renderSeccionesHtml(secciones);
        if (seccionesHtml) {
            html += '<div class="ai-analisis-panel">' + seccionesHtml + '</div>';
        } else if (resumen) {
            html += renderResumenTextoHtml(resumen);
        } else if (textoCrudo) {
            html += renderResumenTextoHtml(
                textoCrudo.length > 500 ? textoCrudo.substring(0, 500).trim() + '…' : textoCrudo
            );
        }

        if (campos.length > 0) {
            html += '<div class="ai-analisis-seccion mt-3">' +
                '<h4 class="ai-analisis-seccion__titulo">Datos detectados</h4>' +
                '<ul class="small mb-0 ps-3">' + campos.join('') + '</ul></div>';
        }

        if (textoCrudo) {
            var extracto = textoCrudo.length > 1200
                ? textoCrudo.substring(0, 1200).trim() + '…'
                : textoCrudo;
            html += '<details class="small mt-3">' +
                '<summary class="fw-semibold mb-1">Texto extraído del documento</summary>' +
                '<pre class="bg-light rounded p-2 mb-0 ai-analisis-raw">'
                + escapeHtml(extracto) + '</pre></details>';
        }

        if (!seccionesHtml && !resumen && campos.length === 0 && !textoCrudo) {
            html += '<p class="small text-secondary mb-0">El archivo se procesó, pero no se encontró texto legible para mostrar.</p>';
        }

        container.innerHTML = html;
    }

    function formatDate(iso) {
        if (!iso) return '';
        var value = typeof iso === 'string' ? iso : String(iso);
        var parts = value.split('-');
        if (parts.length !== 3) return value;
        return parts[2] + '/' + parts[1] + '/' + parts[0];
    }

    function applyToConyugeForm(datos) {
        const nombres = pick(datos, 'nombresCompletos', 'NombresCompletos');
        const dni = pick(datos, 'dni', 'Dni');
        const direccion = pick(datos, 'direccion', 'Direccion');
        const fechaNac = pick(datos, 'fechaNacimiento', 'FechaNacimiento');

        const map = {
            'FormConyuge.Nombres': nombres,
            'FormConyuge.Dni': dni,
            'FormConyuge.Direccion': direccion
        };

        Object.keys(map).forEach(name => {
            const el = document.querySelector('[name="' + name + '"]');
            if (el && map[name]) {
                el.value = map[name];
            }
        });

        const fechaNacEl = document.querySelector('[name="FormConyuge.FechaNacimiento"]');
        if (fechaNacEl && fechaNac) {
            fechaNacEl.value = fechaNac;
        }
    }

    function renderOcrPanel(container, datos, confianza) {
        if (!container) return;
        container.classList.remove('d-none');
        const nombres = pick(datos, 'nombresCompletos', 'NombresCompletos');
        const dni = pick(datos, 'dni', 'Dni');
        const fechaNac = pick(datos, 'fechaNacimiento', 'FechaNacimiento');
        const fechaMat = pick(datos, 'fechaMatrimonio', 'FechaMatrimonio');
        const direccion = pick(datos, 'direccion', 'Direccion');
        const tipo = pick(datos, 'tipoDocumentoDetectado', 'TipoDocumentoDetectado');
        const conf = confianza ?? pick(datos, 'confianza', 'Confianza') ?? 0;
        container.innerHTML =
            '<div class="alert alert-info border-0 small mb-0">' +
            '<strong>Datos extraídos (confianza ' + Math.round(conf) + '%)</strong>' +
            '<ul class="mb-0 mt-2">' +
            (nombres ? '<li>Nombres: ' + nombres + '</li>' : '') +
            (dni ? '<li>DNI: ' + dni + '</li>' : '') +
            (fechaNac ? '<li>Nacimiento: ' + formatDate(fechaNac) + '</li>' : '') +
            (fechaMat ? '<li>Matrimonio: ' + formatDate(fechaMat) + '</li>' : '') +
            (direccion ? '<li>Dirección: ' + direccion + '</li>' : '') +
            (tipo ? '<li>Tipo detectado: ' + tipo + '</li>' : '') +
            '</ul></div>';
    }

    window.BreakSystemAi = {
        extractOcr: extractOcr,
        analyzeDocument: analyzeDocument,
        applyToConyugeForm: applyToConyugeForm,
        renderOcrPanel: renderOcrPanel,
        renderAnalysisPanel: renderAnalysisPanel,
        initDocumentAnalyzer: function (btnId, fileInputId, panelId) {
            const btn = document.getElementById(btnId);
            const fileInput = document.getElementById(fileInputId);
            const panel = document.getElementById(panelId);
            if (!btn || !fileInput) return;
            if (btn.getAttribute('data-ai-bound') === '1') return;
            btn.setAttribute('data-ai-bound', '1');

            btn.addEventListener('click', () => fileInput.click());
            fileInput.addEventListener('change', async function () {
                if (!fileInput.files?.length) return;
                if (panel) {
                    panel.classList.remove('d-none');
                    panel.innerHTML = '<div class="small text-secondary">Analizando documento…</div>';
                }

                try {
                    const result = await analyzeDocument(fileInput.files[0]);
                    renderAnalysisPanel(panel, result);
                } catch {
                    if (panel) {
                        panel.innerHTML = '<div class="alert alert-danger border-0 small mb-0">Error al analizar el documento.</div>';
                    }
                } finally {
                    fileInput.value = '';
                }
            });
        },
        initDocumentUpload: function (fileInputId, panelId, tipoSelectName) {
            const fileInput = document.getElementById(fileInputId);
            const panel = document.getElementById(panelId);
            if (!fileInput) return;
            if (fileInput.getAttribute('data-ai-bound') === '1') return;
            fileInput.setAttribute('data-ai-bound', '1');

            fileInput.addEventListener('change', async function () {
                if (!fileInput.files || fileInput.files.length === 0) return;

                const tipoSelect = tipoSelectName
                    ? document.querySelector('[name="' + tipoSelectName + '"]')
                    : null;
                const tipo = tipoSelect ? tipoSelect.options[tipoSelect.selectedIndex]?.text : null;

                if (panel) {
                    panel.innerHTML = '<div class="small text-secondary">Extrayendo datos…</div>';
                    panel.classList.remove('d-none');
                }

                try {
                    const result = await extractOcr(fileInput.files[0], tipo);
                    const exito = pick(result, 'exito', 'Exito');
                    const datos = pick(result, 'datos', 'Datos') || {};
                    if (!exito) {
                        if (panel) {
                            panel.innerHTML = '<div class="alert alert-warning border-0 small mb-0">' +
                                (pick(result, 'error', 'Error') || 'No se pudieron extraer datos.') + '</div>';
                        }
                        return;
                    }

                    renderOcrPanel(panel, datos, pick(datos, 'confianza', 'Confianza'));

                    const obs = document.querySelector('[name="Observaciones"]');
                    const nombres = pick(datos, 'nombresCompletos', 'NombresCompletos');
                    const dni = pick(datos, 'dni', 'Dni');
                    if (obs && nombres) {
                        obs.value = 'OCR: ' + nombres + (dni ? ' · DNI ' + dni : '');
                    }

                    sessionStorage.setItem('breaksystem.ocr', JSON.stringify(result.datos));
                } catch {
                    if (panel) {
                        panel.innerHTML = '<div class="alert alert-danger border-0 small mb-0">Error al procesar el documento.</div>';
                    }
                }
            });
        },
        initExpedienteDetails: function (expedienteId) {
            const validacionEl = document.getElementById('ai-validacion-expediente');
            const observacionEl = document.getElementById('ai-observacion-expediente');

            if (validacionEl && !validacionEl.querySelector('.alert')) {
                fetch('/api/Ai/expedientes/' + expedienteId + '/validar-requisitos', {
                    credentials: 'same-origin'
                })
                    .then(r => {
                        if (!r.ok) throw new Error('HTTP ' + r.status);
                        return r.json();
                    })
                    .then(data => {
                        const completo = pick(data, 'completo', 'Completo');
                        const badge = completo ? 'success' : 'warning';
                        const estado = pick(data, 'estado', 'Estado');
                        const mensaje = pick(data, 'mensaje', 'Mensaje');
                        const faltantes = pick(data, 'documentosFaltantes', 'DocumentosFaltantes') || [];
                        validacionEl.innerHTML =
                            '<div class="alert alert-' + badge + ' border-0 small mb-2">' +
                            '<strong>' + estado + '</strong>: ' + mensaje + '</div>' +
                            (faltantes.length
                                ? '<p class="small text-secondary mb-0">Faltantes: ' + faltantes.join(', ') + '</p>'
                                : '');
                    })
                    .catch(() => {
                        validacionEl.innerHTML = '<p class="small text-secondary mb-0">No se pudo validar requisitos.</p>';
                    });
            }

            const ocrFile = document.getElementById('ocr-file-conyuge');
            const ocrPanel = document.getElementById('ocr-panel-conyuge');

            if (ocrFile) {
                ocrFile.addEventListener('change', async function () {
                    if (!ocrFile.files?.length) return;
                    ocrPanel?.classList.remove('d-none');
                    if (ocrPanel) ocrPanel.textContent = 'Extrayendo…';

                    try {
                        const result = await extractOcr(ocrFile.files[0]);
                        const exito = pick(result, 'exito', 'Exito');
                        const datos = pick(result, 'datos', 'Datos') || {};
                        if (!exito) {
                            if (ocrPanel) ocrPanel.textContent = pick(result, 'error', 'Error') || 'Sin datos.';
                            return;
                        }
                        applyToConyugeForm(datos);
                        renderOcrPanel(ocrPanel, datos, pick(datos, 'confianza', 'Confianza'));
                    } catch {
                        if (ocrPanel) ocrPanel.textContent = 'Error OCR.';
                    } finally {
                        ocrFile.value = '';
                    }
                });
            }

            const stored = sessionStorage.getItem('breaksystem.ocr');
            if (stored) {
                try {
                    applyToConyugeForm(JSON.parse(stored));
                } catch { /* ignore */ }
            }

            const btnObs = document.getElementById('btn-generar-observacion');
            if (btnObs && observacionEl) {
                btnObs.addEventListener('click', async function () {
                    observacionEl.textContent = 'Generando…';
                    try {
                        const r = await fetch('/api/Ai/expedientes/' + expedienteId + '/observacion-automatica', {
                            method: 'POST',
                            credentials: 'same-origin'
                        });
                        if (!r.ok) throw new Error('HTTP ' + r.status);
                        const data = await r.json();
                        observacionEl.textContent = pick(data, 'observacion', 'Observacion') || '';
                    } catch {
                        observacionEl.textContent = 'No se pudo generar la observación.';
                    }
                });
            }
        }
    };

    function initWhenReady() {
        var root = document.querySelector('[data-expediente-ai]');
        if (!root) return;
        var id = parseInt(root.getAttribute('data-expediente-id') || '', 10);
        if (!id) return;
        window.BreakSystemAi.initExpedienteDetails(id);
    }

    function initAllAiPanels() {
        [
            ['btn-ai-analizar', 'ai-analizar-archivo', 'ai-analisis-resultado'],
            ['btn-ai-demo', 'ai-demo-archivo', 'ai-demo-resultado']
        ].forEach(function (ids) {
            if (document.getElementById(ids[0])) {
                window.BreakSystemAi.initDocumentAnalyzer(ids[0], ids[1], ids[2]);
            }
        });

        if (document.getElementById('archivoInput') && document.getElementById('ocr-panel-upload')) {
            window.BreakSystemAi.initDocumentUpload('archivoInput', 'ocr-panel-upload', 'IdTipoDocumento');
        }
    }

    function initAiDocumentPage() {
        initWhenReady();
        initAllAiPanels();
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initAiDocumentPage);
    } else {
        initAiDocumentPage();
    }
})();
