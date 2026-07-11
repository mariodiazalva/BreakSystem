(function () {
    'use strict';

    function initDocumentoEnvio() {
        var form = document.getElementById('docForm');
        var btn = document.getElementById('submitBtn');
        var spinner = document.getElementById('spinner');
        var dropzone = document.getElementById('dropzone');
        var fileInput = document.querySelector('input[name="Archivo"]');
        var expedienteSelect = document.querySelector('select[name="IdExpediente"]');
        var numeroExpInput = document.querySelector('input[name="NumeroExpediente"]');

        if (form && btn && spinner) {
            form.addEventListener('submit', function () {
                btn.disabled = true;
                spinner.classList.remove('d-none');
            });
        }

        if (dropzone && fileInput) {
            ['dragenter', 'dragover'].forEach(function (evt) {
                dropzone.addEventListener(evt, function (e) {
                    e.preventDefault();
                    e.stopPropagation();
                    dropzone.classList.add('border-primary');
                });
            });
            ['dragleave', 'drop'].forEach(function (evt) {
                dropzone.addEventListener(evt, function (e) {
                    e.preventDefault();
                    e.stopPropagation();
                    dropzone.classList.remove('border-primary');
                });
            });
            dropzone.addEventListener('drop', function (e) {
                if (e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files.length > 0) {
                    fileInput.files = e.dataTransfer.files;
                    fileInput.dispatchEvent(new Event('change', { bubbles: true }));
                }
            });
        }

        if (expedienteSelect && numeroExpInput) {
            expedienteSelect.addEventListener('change', function () {
                var text = expedienteSelect.options[expedienteSelect.selectedIndex]?.text || '';
                if (!numeroExpInput.value || numeroExpInput.value.trim().length === 0) {
                    numeroExpInput.value = text.startsWith('#') ? text.substring(1) : text;
                }
            });
        }
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initDocumentoEnvio);
    } else {
        initDocumentoEnvio();
    }
})();
