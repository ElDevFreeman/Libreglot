// The learner's progress, as key/value records in IndexedDB (see IndexedDbStorage.cs).
const DB = "libreglot", STORE = "progress";
let opening;

function open() {
    return opening ??= new Promise((resolve, reject) => {
        const request = indexedDB.open(DB, 1);
        request.onupgradeneeded = () => request.result.createObjectStore(STORE);
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => { opening = undefined; reject(request.error); };
    });
}

export async function load() {
    // Ask the browser not to clear it when space runs low; it may say no, and that's fine.
    navigator.storage?.persist?.().catch(() => { });
    const db = await open();
    return new Promise((resolve, reject) => {
        const values = {};
        const request = db.transaction(STORE, "readonly").objectStore(STORE).openCursor();
        request.onsuccess = () => {
            const cursor = request.result;
            if (!cursor) return resolve(values);
            values[cursor.key] = cursor.value;
            cursor.continue();
        };
        request.onerror = () => reject(request.error);
    });
}

export async function save(changes) {
    const db = await open();
    return new Promise((resolve, reject) => {
        const tx = db.transaction(STORE, "readwrite");
        const store = tx.objectStore(STORE);
        for (const [key, value] of Object.entries(changes)) {
            if (value === null) store.delete(key);
            else store.put(value, key);
        }
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
        tx.onabort = () => reject(tx.error);
    });
}
