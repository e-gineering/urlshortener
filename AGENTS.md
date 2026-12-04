# AGENTS.md

Guidance for AI coding agents working in this repository.

## Style rules

- Do not use unicode characters such as em dashes, en dashes, or the ellipsis character. Use a plain hyphen or spell things out instead.
- Use plain, literal language. Do not use idioms or figurative expressions (for example "bikeshed", "low-hanging fruit", "bitten you before").
- Do not use clever language. Always be clear.

## Project overview

.NET 10 minimal API URL shortener with QR code generation, backed by Azure Table Storage. See README.md for setup and running instructions.

## Structure

- Egineering.UrlShortener - main web app; Program.cs holds the minimal API endpoints
- Egineering.UrlShortener.Services - business logic, Azure Table Storage service, QR code service
- wwwroot - static frontend (HTML, CSS, JS)

## Conventions

- Write endpoints (POST/PUT/PATCH under /api) are protected by a shared security token checked in ValidateAuthHeader in Program.cs, not a full auth framework.
- Keep endpoint handlers in Program.cs as minimal APIs; put business logic in the Services project.

## Frontend

The frontend is plain JavaScript with ES modules and no library or build step. If keeping the page in sync with data becomes hard to manage, Lit is the library to consider adding.

- Write page text with `textContent`. Never use `innerHTML` with data, because a value such as a link name could contain HTML or script.
- Put markup in `<template>` elements in the HTML, not in JavaScript strings.
- Load scripts with `<script type="module">`, and share code with `import` and `export`. Use the `.js` extension.
- Do not use inline event handlers such as `onclick`. Use `addEventListener`, with one listener on the container for a list of items.
- Use one small script per page, plus shared modules such as `js/account.js` for the sign-in state in the header.
