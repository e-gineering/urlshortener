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
    card.querySelector('.qr-code-button').dataset.vanity = url.vanity;

    return card;
}

function toggleQRCode(button) {
    const qrCodeImage = button.closest('.mdc-card').querySelector('.qr-code');

    if (qrCodeImage.style.display === 'block') {
        qrCodeImage.style.display = 'none';
        return;
    }

    if (!qrCodeImage.getAttribute('src')) {
        qrCodeImage.addEventListener('error', () => {
            console.error('Error loading QR code:', qrCodeImage.src);
            qrCodeImage.removeAttribute('src');
            qrCodeImage.style.display = 'none';
        }, { once: true });
        qrCodeImage.src = `/api/urls/${encodeURIComponent(button.dataset.vanity)}/qr`;
    }
    qrCodeImage.style.display = 'block';
}
