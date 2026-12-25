import { api, ApiError, loadSession, saveSession, type Reservation, type Restaurant } from './api';
import { addDays, formatTime, today, toUtc } from './time';

function find<T extends Element>(selector: string, parent: ParentNode = document): T {
  const element = parent.querySelector<T>(selector);
  if (!element) throw new Error(`Missing element: ${selector}`);
  return element;
}

const loginView = find<HTMLElement>('#login');
const loginForm = find<HTMLFormElement>('#login-form');
const panel = find<HTMLElement>('#panel');
const restaurantSelect = find<HTMLSelectElement>('#restaurant');
const dateInput = find<HTMLInputElement>('#date');
const summary = find<HTMLElement>('#summary');
const dayError = find<HTMLElement>('#day-error');
const list = find<HTMLUListElement>('#reservations');
const form = find<HTMLFormElement>('#new-reservation');
const formError = find<HTMLElement>('.error', form);
const tableSelect = find<HTMLSelectElement>('[name=tableId]', form);
const nameInput = find<HTMLInputElement>('[name=name]', form);
const emailInput = find<HTMLInputElement>('[name=email]', form);
const phoneInput = find<HTMLInputElement>('[name=phone]', form);

let restaurants: Restaurant[] = [];

function currentRestaurant(): Restaurant {
  const restaurant = restaurants.find((r) => r.id === Number(restaurantSelect.value));
  if (!restaurant) throw new Error('No restaurant selected');
  return restaurant;
}

function describe(error: unknown): string {
  if (!(error instanceof ApiError)) return 'Não foi possível contactar o servidor. Tenta de novo.';
  switch (error.status) {
    case 409:
      return 'Essa mesa acabou de ser reservada. Escolhe outra.';
    case 422: {
      const { opensAt, closesAt } = currentRestaurant();
      return `Escolhe uma hora no futuro e dentro do horário (${opensAt.slice(0, 5)} às ${closesAt.slice(0, 5)}). A reserva tem de acabar antes do fecho.`;
    }
    case 400:
      return 'Confirma os dados: há um campo inválido.';
    default:
      return 'Algo correu mal. Tenta de novo.';
  }
}

/** Runs an action and shows its error. An expired login goes back to the login form. */
async function attempt(errorElement: HTMLElement, action: () => Promise<void>): Promise<void> {
  errorElement.textContent = '';
  try {
    await action();
  } catch (error) {
    if (error instanceof ApiError && error.status === 401 && loadSession()) {
      signOut('A sessão expirou. Entra de novo.');
    } else {
      errorElement.textContent = describe(error);
    }
  }
}

function signOut(message = ''): void {
  saveSession(null);
  list.replaceChildren();
  panel.hidden = true;
  loginView.hidden = false;
  find('.error', loginForm).textContent = message;
}

async function openPanel(): Promise<void> {
  const session = loadSession();
  if (!session) return signOut();
  if (session.role === 'Customer') return signOut('Este painel é só para funcionários.');

  restaurants = session.restaurantId ? [await api.restaurant(session.restaurantId)] : await api.restaurants();
  if (restaurants.length === 0) return signOut('Ainda não há restaurantes. Cria um através da API.');

  restaurantSelect.replaceChildren(...restaurants.map((r) => new Option(r.name, String(r.id))));
  restaurantSelect.disabled = restaurants.length === 1;
  dateInput.value = today(currentRestaurant().timeZoneId);
  loginView.hidden = true;
  panel.hidden = false;
  await refresh();
}

async function refresh(): Promise<void> {
  await Promise.all([attempt(dayError, showDay), attempt(formError, showFreeTables)]);
}

async function showDay(): Promise<void> {
  const restaurant = currentRestaurant();
  const date = dateInput.value;
  const reservations = await api.reservations(restaurant.id, date);
  // Ignore an answer that arrives after the user moved on to another day.
  if (date !== dateInput.value || restaurant !== currentRestaurant()) return;

  const confirmed = reservations.filter((r) => r.status === 'Confirmed');
  const people = confirmed.reduce((total, r) => total + r.partySize, 0);
  summary.textContent = confirmed.length
    ? `${confirmed.length} ${confirmed.length === 1 ? 'reserva' : 'reservas'}, ${people} ${people === 1 ? 'pessoa' : 'pessoas'}`
    : 'Sem reservas';
  list.replaceChildren(...reservations.map((r) => createRow(r, restaurant.timeZoneId)));
}

function createRow(reservation: Reservation, timeZone: string): HTMLLIElement {
  const row = document.createElement('li');
  const cancelled = reservation.status === 'Cancelled';
  row.classList.toggle('cancelled', cancelled);

  const add = (className: string, text: string) => {
    const element = document.createElement('span');
    element.className = className;
    element.textContent = text;
    row.append(element);
  };
  add('time', `${formatTime(reservation.startsAt, timeZone)}–${formatTime(reservation.endsAt, timeZone)}`);
  add('customer', reservation.customerName);
  add('details', `Mesa ${reservation.tableNumber}, ${reservation.partySize} ${reservation.partySize === 1 ? 'pessoa' : 'pessoas'}`);

  if (cancelled) {
    add('status', 'Cancelada');
  } else if (new Date(reservation.startsAt) > new Date()) {
    const button = document.createElement('button');
    button.className = 'quiet';
    button.textContent = 'Cancelar';
    button.setAttribute('aria-label', `Cancelar a reserva de ${reservation.customerName}`);
    button.addEventListener('click', () => {
      if (!confirm(`Cancelar a reserva de ${reservation.customerName}?`)) return;
      button.disabled = true;
      void attempt(dayError, async () => {
        await api.cancel(reservation.id);
        await refresh();
      }).finally(() => (button.disabled = false));
    });
    row.append(button);
  }
  return row;
}

function readSlot(): { startsAt: string; partySize: number } | null {
  const time = find<HTMLInputElement>('[name=time]', form);
  const partySize = find<HTMLInputElement>('[name=partySize]', form);
  if (!dateInput.value || !time.validity.valid || !partySize.validity.valid) return null;
  return {
    startsAt: toUtc(dateInput.value, time.value, currentRestaurant().timeZoneId),
    partySize: partySize.valueAsNumber,
  };
}

let latestSearch = 0;

/** Offers the smallest table that fits first, so big tables stay free for big groups. */
async function showFreeTables(): Promise<void> {
  const search = ++latestSearch;
  tableSelect.replaceChildren();
  const slot = readSlot();
  if (!slot) return;

  const tables = await api.freeTables(currentRestaurant().id, slot.startsAt, slot.partySize);
  if (search !== latestSearch) return;
  tableSelect.replaceChildren(
    ...(tables.length
      ? tables.map((t) => new Option(`Mesa ${t.number} (${t.capacity} lugares)`, String(t.id)))
      : [new Option('Nenhuma mesa livre', '')]),
  );
}

loginForm.addEventListener('submit', (event) => {
  event.preventDefault();
  const data = new FormData(loginForm);
  const error = find<HTMLElement>('.error', loginForm);
  void (async () => {
    error.textContent = '';
    try {
      saveSession(await api.login(String(data.get('email')), String(data.get('password'))));
      find<HTMLInputElement>('[name=password]', loginForm).value = '';
      await openPanel();
    } catch (failure) {
      const status = failure instanceof ApiError ? failure.status : 0;
      error.textContent =
        status === 401
          ? 'Email ou palavra-passe incorretos.'
          : status === 429
            ? 'Demasiadas tentativas. Espera um minuto.'
            : 'Não foi possível entrar. Tenta de novo.';
    }
  })();
});

find('#demo button').addEventListener('click', () => {
  find<HTMLInputElement>('[name=email]', loginForm).value = 'staff@demo.example';
  find<HTMLInputElement>('[name=password]', loginForm).value = 'demo-password';
  loginForm.requestSubmit();
});

api
  .isDemo()
  .then((isDemo) => (find<HTMLElement>('#demo').hidden = !isDemo))
  .catch(() => {}); // Only a convenience: the login form works without it.

form.addEventListener('submit', (event) => {
  event.preventDefault();
  const button = find<HTMLButtonElement>('button', form);
  button.disabled = true;
  void attempt(formError, async () => {
    const slot = readSlot();
    if (!slot) return;
    const customer =
      (await api.findCustomer(emailInput.value)) ??
      (await api.createCustomer({
        name: nameInput.value,
        email: emailInput.value,
        phone: phoneInput.value || null,
      }));
    try {
      await api.reserve({ ...slot, tableId: Number(tableSelect.value), customerId: customer.id });
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) await showFreeTables();
      throw error;
    }
    nameInput.value = emailInput.value = phoneInput.value = '';
    await refresh();
  }).finally(() => (button.disabled = false));
});

// Returning customers: fill in what is already known.
emailInput.addEventListener('change', () => {
  if (!emailInput.validity.valid) return;
  void attempt(formError, async () => {
    const customer = await api.findCustomer(emailInput.value);
    if (!customer) return;
    nameInput.value = customer.name;
    phoneInput.value = customer.phone ?? '';
  });
});

for (const name of ['time', 'partySize']) {
  find(`[name=${name}]`, form).addEventListener('change', () => void attempt(formError, showFreeTables));
}

function moveDay(days: number): void {
  if (!dateInput.value) return;
  dateInput.value = addDays(dateInput.value, days);
  void refresh();
}

find('#previous-day').addEventListener('click', () => moveDay(-1));
find('#next-day').addEventListener('click', () => moveDay(1));
dateInput.addEventListener('change', () => dateInput.value && void refresh());
restaurantSelect.addEventListener('change', () => void refresh());
find('#logout').addEventListener('click', () => signOut());

openPanel().catch((error: unknown) =>
  signOut(error instanceof ApiError && error.status === 401 ? 'A sessão expirou. Entra de novo.' : 'Não foi possível contactar o servidor.'),
);
