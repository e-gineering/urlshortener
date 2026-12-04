import { loadAccount } from './account.js';

const cardTemplate = document.getElementById('url-card');
const cards = document.getElementById('cards');

cards.addEventListener('click', event => {
    const button = event.target.closest('button');
    if (!button) {
        return;
    }

    if (button.classList.contains('copy-short-url-button')) {
        navigator.clipboard.writeText(button.dataset.url);
    } else if (button.classList.contains('qr-code-button')) {
        toggleQRCode(button);
    }
});

loadAccount();
loadCards();

async function loadCards() {
    try {
        const response = await fetch('/api/urls');
        if (!response.ok) {
            throw new Error(`HTTP ${response.status}`);
        }
        renderCards(await response.json());
    } catch (error) {
        console.error('Error loading URLs:', error);
    }
}

function renderCards(urls) {
    cards.replaceChildren(...urls.map(createCard));

    for (const button of cards.querySelectorAll('.mdc-button')) {
        mdc.ripple.MDCRipple.attachTo(button);
    }
}

function createCard(url) {
    const card = cardTemplate.content.cloneNode(true);
    const shortUrl = `${location.origin}/${url.vanity}`;

    card.querySelector('.name').textContent = url.name;

    const vanity = card.querySelector('.vanity');
    vanity.href = shortUrl;
    vanity.textContent = url.vanity;

    card.querySelector('.url').textContent = url.url;
    card.querySelector('.visits').textContent = url.visits;
    card.querySelector('.copy-short-url-button').dataset.url = shortUrl;
    card.querySelector('.qr-code-button').dataset.url = shortUrl;

    return card;
}

async function toggleQRCode(button) {
    const qrCodeImage = button.closest('.mdc-card').querySelector('.qr-code');

    if (qrCodeImage.style.display === 'block') {
        qrCodeImage.style.display = 'none';
        return;
    }

    try {
        // POST instead of GET /api/qr/{url}: App Service decodes %2F in the path, so a URL with slashes does not match the route.
        const response = await fetch('/api/qr', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ url: btoa(button.dataset.url) })
        });
        if (!response.ok) {
            throw new Error(`HTTP ${response.status}`);
        }

        URL.revokeObjectURL(qrCodeImage.src);
        qrCodeImage.src = URL.createObjectURL(await response.blob());
        qrCodeImage.style.display = 'block';
    } catch (error) {
        console.error('Error generating QR code:', error);
    }
}
