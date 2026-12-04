export async function loadAccount() {
    let user = null;

    try {
        const response = await fetch('/api/me');
        if (response.ok) {
            user = await response.json();
        }
    } catch (error) {
        console.error('Error loading the signed-in user:', error);
    }

    renderAccount(user);
    return user;
}

function renderAccount(user) {
    if (!user) {
        document.getElementById('sign-in').hidden = false;
        return;
    }

    const signOut = document.getElementById('sign-out');
    signOut.querySelector('#user-name').textContent = user.name || user.username;
    signOut.elements.__RequestVerificationToken.value = user.antiforgeryToken;
    signOut.hidden = false;
}
