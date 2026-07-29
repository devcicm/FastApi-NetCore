/**
 * CPanel E2E Tests using Playwright
 * Run with: node cpanel-tests.js
 *
 * Prerequisites:
 * - npm install playwright
 * - npx playwright install chromium
 */

const { chromium } = require('playwright');

const CPANEL_URL = 'http://localhost:15100';
const API_URL = 'http://localhost:15099';

let testsPassed = 0;
let testsFailed = 0;

async function runTests() {
    console.log('=== CPanel E2E Tests ===\n');

    const browser = await chromium.launch({ headless: true });

    try {
        await testLoginPageLoads(browser);
        console.log('[PASS] Login page loads correctly');
        testsPassed++;

        await testLoginWithCredentials(browser);
        console.log('[PASS] Login with valid credentials works');
        testsPassed++;

        await testDashboardLoads(browser);
        console.log('[PASS] Dashboard loads after login');
        testsPassed++;

        await testEventsPageLoads(browser);
        console.log('[PASS] Events page loads');
        testsPassed++;

        await testSSEConnection(browser);
        console.log('[PASS] SSE connection established');
        testsPassed++;

        await testAPIEventsEndpoint(browser);
        console.log('[PASS] API /api/events endpoint works');
        testsPassed++;

        await testAPINotificationsConfigEndpoint(browser);
        console.log('[PASS] API /api/notifications/config endpoint works');
        testsPassed++;

        await testTenantCreation(browser);
        console.log('[PASS] Tenant creation works');
        testsPassed++;

        await testContractCreation(browser);
        console.log('[PASS] Contract creation works');
        testsPassed++;

    } catch (error) {
        console.log(`[FAIL] ${error.message}`);
        testsFailed++;
    } finally {
        await browser.close();
    }

    console.log(`\n=== Results: ${testsPassed} passed, ${testsFailed} failed ===`);
    process.exit(testsFailed > 0 ? 1 : 0);
}

async function testLoginPageLoads(browser) {
    const page = await browser.newPage();
    await page.goto(`${CPANEL_URL}/cpanel/`);
    const title = await page.title();
    if (!title.includes('Login') && !title.includes('CPanel')) {
        throw new Error(`Expected login page title, got: ${title}`);
    }
    await page.close();
}

async function testLoginWithCredentials(browser) {
    const page = await browser.newPage();
    await page.goto(`${CPANEL_URL}/cpanel/`);

    await page.fill('#email', 'admin@cpanel.local');
    await page.fill('#password', 'admin123');
    await page.click('#loginBtn');

    await page.waitForURL('**/dashboard.html**', { timeout: 10000 });

    const token = await page.evaluate(() => localStorage.getItem('cpanel_token'));
    if (!token) {
        throw new Error('Login failed - no token stored');
    }

    await page.close();
}

async function testDashboardLoads(browser) {
    const page = await browser.newPage();
    await page.goto(`${CPANEL_URL}/cpanel/`);

    await page.fill('#email', 'admin@cpanel.local');
    await page.fill('#password', 'admin123');
    await page.click('#loginBtn');
    await page.waitForURL('**/dashboard.html**');

    const title = await page.title();
    if (!title.includes('Dashboard')) {
        throw new Error(`Expected dashboard title, got: ${title}`);
    }

    const metricsVisible = await page.isVisible('#totalRequests');
    if (!metricsVisible) {
        throw new Error('Dashboard metrics not visible');
    }

    await page.close();
}

async function testEventsPageLoads(browser) {
    const page = await browser.newPage();
    await page.goto(`${CPANEL_URL}/cpanel/`);

    await page.fill('#email', 'admin@cpanel.local');
    await page.fill('#password', 'admin123');
    await page.click('#loginBtn');
    await page.waitForURL('**/dashboard.html**');

    await page.goto(`${CPANEL_URL}/cpanel/events.html`);
    await page.waitForSelector('#eventsContainer');

    await page.close();
}

async function testSSEConnection(browser) {
    const page = await browser.newPage();
    await page.goto(`${CPANEL_URL}/cpanel/`);

    await page.fill('#email', 'admin@cpanel.local');
    await page.fill('#password', 'admin123');
    await page.click('#loginBtn');
    await page.waitForURL('**/dashboard.html**');

    await page.goto(`${CPANEL_URL}/cpanel/events.html`);
    await page.waitForTimeout(3000);

    const connectionText = await page.textContent('#connectionStatus');
    if (!connectionText.includes('Conectado') && !connectionText.includes('Connected')) {
        throw new Error(`SSE not connected. Status: ${connectionText}`);
    }

    await page.close();
}

async function testAPIEventsEndpoint(browser) {
    const page = await browser.newPage();
    const response = await page.goto(`${CPANEL_URL}/api/events`);

    if (response.status() !== 200) {
        throw new Error(`Expected 200, got ${response.status()}`);
    }

    const contentType = response.headers()['content-type'];
    if (!contentType.includes('application/json')) {
        throw new Error(`Expected JSON response, got: ${contentType}`);
    }

    await page.close();
}

async function testAPINotificationsConfigEndpoint(browser) {
    const page = await browser.newPage();
    const response = await page.goto(`${CPANEL_URL}/api/notifications/config`);

    if (response.status() !== 200) {
        throw new Error(`Expected 200, got ${response.status()}`);
    }

    await page.close();
}

async function testTenantCreation(browser) {
    const page = await browser.newPage();
    await page.goto(`${CPANEL_URL}/cpanel/`);

    await page.fill('#email', 'admin@cpanel.local');
    await page.fill('#password', 'admin123');
    await page.click('#loginBtn');
    await page.waitForURL('**/dashboard.html**');

    await page.goto(`${CPANEL_URL}/cpanel/tenants.html`);
    await page.waitForSelector('#tenantsTableBody');

    const initialCount = await page.locator('tbody tr').count();

    await page.click('button:has-text("Crear")');
    await page.fill('input[name="name"]', 'Test Tenant');
    await page.fill('input[name="email"]', 'test@tenant.com');
    await page.click('button:has-text("Guardar")');

    await page.waitForTimeout(1000);

    const newCount = await page.locator('tbody tr').count();
    if (newCount <= initialCount) {
        throw new Error('Tenant creation did not add a new row');
    }

    await page.close();
}

async function testContractCreation(browser) {
    const page = await browser.newPage();
    await page.goto(`${CPANEL_URL}/cpanel/`);

    await page.fill('#email', 'admin@cpanel.local');
    await page.fill('#password', 'admin123');
    await page.click('#loginBtn');
    await page.waitForURL('**/dashboard.html**');

    await page.goto(`${CPANEL_URL}/cpanel/contracts.html`);
    await page.waitForSelector('#contractsTableBody');

    const initialCount = await page.locator('tbody tr').count();

    await page.click('button:has-text("Crear")');
    await page.waitForSelector('input[name="tenantId"]');
    await page.fill('input[name="tenantId"]', 'test-tenant-1');
    await page.fill('input[name="maxRequestsPerDay"]', '10000');
    await page.click('button:has-text("Guardar")');

    await page.waitForTimeout(1000);

    const newCount = await page.locator('tbody tr').count();
    if (newCount <= initialCount) {
        throw new Error('Contract creation did not add a new row');
    }

    await page.close();
}

runTests().catch(console.error);
