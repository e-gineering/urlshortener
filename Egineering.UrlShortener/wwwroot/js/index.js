const urlCard = document.getElementById('url-card');

fetch('/api/me')
    .then(response => response.ok ? response.json() : null)
    .then(user => renderAccount(user))
    .catch(() => renderAccount(null));

fetch('api/urls')
    .then(response => response.json())
    .then(data => renderCards(data));

function copyUrl(element) {
    navigator.clipboard.writeText(element.dataset.url);
}

function toggleQRCode(element) {
    const card = element.closest('.mdc-card');
    const qrCodeImage = card.querySelector('.qr-code');

    if (qrCodeImage.style.display === 'block') {
        qrCodeImage.style.display = 'none';
        return;
    }

    const shortUrl = element.dataset.url;
    // POST instead of GET /api/qr/{url}: App Service decodes %2F in the path, so a URL with slashes does not match the route.
    fetch('/api/qr', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ url: btoa(shortUrl) })
    })
        .then(response => {
            if (!response.ok) throw new Error(`HTTP ${response.status}`);
            return response.blob();
        })
        .then(blob => {
            const url = window.URL.createObjectURL(blob);
            qrCodeImage.src = url;
            qrCodeImage.style.display = 'block';
        })
        .catch(error => console.error('Error generating QR code:', error));
}

function renderCards(data) {
    const cardsDiv = document.getElementById('cards');

    data.forEach(url => {
        const card = document.importNode(urlCard.content, true);

        card.querySelector('.name').innerHTML = url.name;

        const shortUrl = `${document.URL}${url.vanity}`;

        const vanity = card.querySelector('.vanity');
        vanity.href = shortUrl;
        vanity.innerHTML = url.vanity;

        card.querySelector('.url').innerHTML = url.url;
        card.querySelector('.visits').innerHTML = url.visits;

        card.querySelector('.copy-short-url-button').dataset.url = shortUrl;
        card.querySelector('.qr-code-button').dataset.url = shortUrl;

        addQRCodeElement(card);

        cardsDiv.appendChild(card);

        // Initialize MDC Ripple on buttons
        const buttons = card.querySelectorAll('.mdc-button');
        buttons.forEach(button => {
            mdc.ripple.MDCRipple.attachTo(button);
        });
    });
}

function addQRCodeElement(card) {
    const qrCodeImage = document.createElement('img');
    qrCodeImage.className = 'qr-code';
    qrCodeImage.src = '';
    qrCodeImage.alt = 'QR Code';
    qrCodeImage.style.display = 'none';
    card.querySelector('.card-content').appendChild(qrCodeImage);
}

function renderAccount(user) {
    if (user) {
        const signOut = document.getElementById('sign-out');
        signOut.querySelector('#user-name').textContent = user.name || user.username;
        signOut.elements.__RequestVerificationToken.value = user.antiforgeryToken;
        signOut.hidden = false;
    } else {
        document.getElementById('sign-in').hidden = false;
    }
}
