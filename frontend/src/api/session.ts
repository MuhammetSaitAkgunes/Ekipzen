/** @property twoFactorRequired İki adımlı giriş bu hesap için şart. Yalnız çalışan olan isterse kurar. */
export type User = { id: string; name: string; email: string; twoFactorEnabled: boolean; twoFactorRequired: boolean };
export type Session = { accessToken: string; refreshToken: string; user: User };

/** Yeni oturum, silmek için `null`, dokunmamak için `undefined` döner. */
type Decision = (stored: Session | null) => Session | null | undefined;

const DATABASE = "ekipzen";
const STORE = "session";
const KEY = "current";

/**
 * Oturum sekmeler arasında ortaktır ve IndexedDB'de durur. localStorage yetmez: orada bir sekmenin
 * yazdığı değer ötekine gecikmeyle ulaşır, geride kalan sekme kullanılmış yenileme token'ını gönderir
 * ve sunucu oturumu kapatır.
 */
let current: Session | null = null;
const listeners = new Set<() => void>();
const channel = new BroadcastChannel("ekipzen-session");
let database: Promise<IDBDatabase> | undefined;

const openDatabase = () =>
  (database ??= new Promise((resolve, reject) => {
    const request = indexedDB.open(DATABASE, 1);
    request.onupgradeneeded = () => request.result.createObjectStore(STORE);
    request.onsuccess = () => {
      // Kişi site verisini silerse bağlantı kapanır, sonraki işlem yeniden açar.
      request.result.onclose = () => (database = undefined);
      resolve(request.result);
    };
    request.onerror = () => reject(request.error);
  }));

/** Okuma ve yazma tek işlemdedir; iki sekme birbirinin kararını ezemez. */
const changeStored = async (decide: Decision) => {
  const transaction = (await openDatabase()).transaction(STORE, "readwrite");
  return new Promise<{ before: Session | null; after: Session | null }>((resolve, reject) => {
    const store = transaction.objectStore(STORE);
    const read: IDBRequest<Session | undefined> = store.get(KEY);
    let before: Session | null = null;
    let after: Session | null = null;
    read.onsuccess = () => {
      before = read.result ?? null;
      const decision = decide(before);
      after = decision === undefined ? before : decision;
      if (decision) store.put(decision, KEY);
      if (decision === null) store.delete(KEY);
    };
    transaction.oncomplete = () => resolve({ before, after });
    transaction.onabort = () => reject(transaction.error);
  });
};

const publish = (session: Session | null) => {
  if (JSON.stringify(session) === JSON.stringify(current)) return;
  current = session;
  for (const listener of listeners) listener();
};

/** @returns Karardan önceki oturum. */
const change = async (decide: Decision) => {
  let before = current;
  let after: Session | null;
  try {
    ({ before, after } = await changeStored(decide));
  } catch {
    // Tarayıcı saklamaya izin vermiyorsa oturum yalnız bu sekmede, sayfa yenilenene kadar yaşar.
    const decision = decide(current);
    after = decision === undefined ? current : decision;
  }
  publish(after);
  if (before !== after) channel.postMessage(null);
  return before;
};

export const getSession = () => current;

export const subscribeSession = (listener: () => void) => {
  listeners.add(listener);
  return () => void listeners.delete(listener);
};

/** Öteki sekmelerin yazdığını okur. */
export const loadSession = async () => {
  await change(() => undefined);
  return current;
};

export const startSession = (session: Session) => change(() => session);

/**
 * Yalnız tarayıcıda hâlâ aynı kişi açıksa yazar. Token'a değil kişiye bakar: istek sürerken oturum
 * yenilenmiş olabilir.
 *
 * @returns Yazıldıysa `true`.
 */
export const continueSession = async (session: Session) => {
  const before = await change((stored) => (stored?.user.id === session.user.id ? session : undefined));
  return before?.user.id === session.user.id;
};

/** Oturum bu arada değiştiyse (yeni giriş, çıkış) dokunmaz. */
export const replaceSession = (refreshToken: string, next: Session | null) =>
  change((stored) => (stored?.refreshToken === refreshToken ? next : undefined));

/** @returns Silinen oturum. */
export const clearSession = () => change(() => null);

channel.addEventListener("message", () => void loadSession());

// Geri tuşuyla bellekten dönen sayfa, o sırada yapılan çıkışı duymamıştır.
window.addEventListener("pageshow", (event) => {
  if (event.persisted) void loadSession();
});
