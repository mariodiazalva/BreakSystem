// Jarvis · asistente flotante. Maneja la apertura del chat, el envío de
// preguntas a /api/jarvis/ask y el renderizado de respuestas, enlaces y sugerencias.
(function () {
    'use strict';

    var widget = document.getElementById('jarvisWidget');
    if (!widget) return;

    var panel = document.getElementById('jarvisPanel');
    var toggle = document.getElementById('jarvisToggle');
    var closeBtn = document.getElementById('jarvisClose');
    var messages = document.getElementById('jarvisMessages');
    var form = document.getElementById('jarvisForm');
    var input = document.getElementById('jarvisInput');
    var sendBtn = document.getElementById('jarvisSend');

    var isOpen = false;
    var isBusy = false;
    var hasWelcomed = false;
    var chatHistory = [];

    function openPanel() {
        isOpen = true;
        panel.hidden = false;
        // Forzar reflow para que la transición de entrada se aplique.
        void panel.offsetWidth;
        widget.classList.add('jarvis-widget--open');
        toggle.setAttribute('aria-label', 'Cerrar chat con Jarvis');

        if (!hasWelcomed) {
            hasWelcomed = true;
            var usaOpenAi = widget.dataset.openai === 'true';
            var bienvenida = usaOpenAi
                ? 'Hola, soy Jarvis. Puedes preguntarme lo que quieras: sobre BreakSystem, tus expedientes, o cualquier otra cosa. Hablo con libertad.'
                : 'Hola, soy Jarvis, tu asistente de BreakSystem. Pregúntame sobre tus expedientes, documentos, notificaciones o cómo usar el sistema.';
            addBotMessage(
                bienvenida,
                [],
                widget.dataset.authenticated === 'true'
                    ? ['¿Qué apartados tengo?', '¿Cuántos expedientes hay?', 'Documentos pendientes', '¿Dónde estoy?']
                    : ['¿Qué es BreakSystem?', '¿Qué puedes hacer?', '¿Cómo creo un expediente?']
            );
        }

        setTimeout(function () { input.focus(); }, 200);
    }

    function closePanel() {
        isOpen = false;
        widget.classList.remove('jarvis-widget--open');
        toggle.setAttribute('aria-label', 'Abrir chat con Jarvis');
        setTimeout(function () { if (!isOpen) panel.hidden = true; }, 200);
    }

    toggle.addEventListener('click', function () {
        if (isOpen) closePanel(); else openPanel();
    });

    closeBtn.addEventListener('click', closePanel);

    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape' && isOpen) closePanel();
    });

    function scrollToBottom() {
        messages.scrollTop = messages.scrollHeight;
    }

    function addUserMessage(text) {
        var div = document.createElement('div');
        div.className = 'jarvis-msg jarvis-msg--user';
        div.textContent = text;
        messages.appendChild(div);
        scrollToBottom();
    }

    function addBotMessage(text, links, suggestions) {
        var div = document.createElement('div');
        div.className = 'jarvis-msg jarvis-msg--bot';
        div.textContent = text;
        messages.appendChild(div);

        if (links && links.length) {
            var linksWrap = document.createElement('div');
            linksWrap.className = 'jarvis-links';
            links.forEach(function (l) {
                var a = document.createElement('a');
                a.href = l.url;
                a.textContent = l.texto;
                linksWrap.appendChild(a);
            });
            messages.appendChild(linksWrap);
        }

        if (suggestions && suggestions.length) {
            var sugWrap = document.createElement('div');
            sugWrap.className = 'jarvis-suggestions';
            suggestions.forEach(function (s) {
                var btn = document.createElement('button');
                btn.type = 'button';
                btn.textContent = s;
                btn.addEventListener('click', function () {
                    sugWrap.remove();
                    sendMessage(s);
                });
                sugWrap.appendChild(btn);
            });
            messages.appendChild(sugWrap);
        }

        scrollToBottom();
    }

    function showTyping() {
        var div = document.createElement('div');
        div.className = 'jarvis-typing';
        div.id = 'jarvisTyping';
        div.innerHTML = '<span></span><span></span><span></span>';
        messages.appendChild(div);
        scrollToBottom();
    }

    function hideTyping() {
        var typing = document.getElementById('jarvisTyping');
        if (typing) typing.remove();
    }

    function sendMessage(text) {
        var message = (text || '').trim();
        if (!message || isBusy) return;

        isBusy = true;
        sendBtn.disabled = true;
        addUserMessage(message);
        input.value = '';
        showTyping();

        fetch('/api/jarvis/ask', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                message: message,
                path: window.location.pathname,
                history: chatHistory
            })
        })
            .then(function (res) {
                if (!res.ok) throw new Error('HTTP ' + res.status);
                return res.json();
            })
            .then(function (data) {
                hideTyping();
                var respuesta = data.respuesta || 'No obtuve respuesta. Si usas OpenAI, revisa que tu cuenta tenga saldo en platform.openai.com/billing.';
                chatHistory.push({ role: 'user', content: message });
                chatHistory.push({ role: 'assistant', content: respuesta });
                if (chatHistory.length > 20) {
                    chatHistory = chatHistory.slice(-20);
                }
                addBotMessage(
                    respuesta,
                    data.enlaces,
                    data.sugerencias
                );
            })
            .catch(function () {
                hideTyping();
                addBotMessage('Ups, no pude procesar tu pregunta en este momento. Inténtalo de nuevo en unos segundos.');
            })
            .finally(function () {
                isBusy = false;
                sendBtn.disabled = false;
                input.focus();
            });
    }

    form.addEventListener('submit', function (e) {
        e.preventDefault();
        sendMessage(input.value);
    });
})();
