// Each source is cached on its own, so one failing or rate-limited API
// never discards (or overwrites) the data of the other.
const CACHE_PREFIX = "aspnet_conventions_data";
const LEGACY_CACHE_KEY = "aspnet_conventions_data"; // single-entry format used before
const CACHE_DURATION = 30 * 60 * 1000; // 30 minutes

const SOURCES = {
    github: {
        url: "https://api.github.com/repos/keizrivas/AspNetConventions",
        // A rate-limited or failed request still returns JSON (an error
        // message), so check for a real repository payload before caching.
        isValid: data => Boolean(data) && typeof data.stargazers_count === "number"
    },
    nuget: {
        url: "https://azuresearch-usnc.nuget.org/query?q=packageid:AspNetConventions",
        isValid: data => Boolean(data) && Array.isArray(data.data) && data.data.length > 0
    }
};

function readCache(name) {
    try {
        const cached = localStorage.getItem(`${CACHE_PREFIX}:${name}`);
        return cached ? JSON.parse(cached) : null;
    } catch {
        return null; // storage unavailable or corrupted entry
    }
}

function writeCache(name, data) {
    try {
        localStorage.setItem(`${CACHE_PREFIX}:${name}`, JSON.stringify({
            expiry: Date.now() + CACHE_DURATION,
            data
        }));
    } catch {
        // Storage full or unavailable: the data is still applied for this visit
    }
}

async function fetchSource(source) {
    // "no-cache" makes the browser revalidate, so its HTTP cache can never
    // hand back an older response than the API currently serves.
    const response = await fetch(source.url, { cache: "no-cache" });
    if (!response.ok) {
        throw new Error(`${response.status} ${response.statusText}`);
    }

    const data = await response.json();
    if (!source.isValid(data)) {
        throw new Error("Unexpected response");
    }

    return data;
}

export default {
    name: "AspNetConventions",
    fullName: "AspNetConventions",
    version: "1.0.0",
    authors: [],
    forksCount: 0,
    watchersCount: 0,
    totalDownloads: 0,
    stargazersCount: 0,
    // Only true once the NuGet download count actually resolved. Nothing on the
    // landing page surfaces the counter today; the flag is kept so a future
    // consumer can tell a real zero from "not loaded yet".
    hasDownloads: false,
    _refreshing: false,

    init() {
        try {
            localStorage.removeItem(LEGACY_CACHE_KEY);
        } catch {
            // Storage unavailable
        }

        this.refresh();

        // Mobile browsers restore a closed or backgrounded tab from memory
        // without running the page's scripts again, so the data shown would
        // never expire. Check again whenever the page comes back.
        window.addEventListener("pageshow", event => {
            if (event.persisted) {
                this.refresh();
            }
        });
        document.addEventListener("visibilitychange", () => {
            if (document.visibilityState === "visible") {
                this.refresh();
            }
        });
    },

    // Applies cached data that is still fresh and fetches the rest.
    // Cheap to call often: nothing is requested while the cache is valid.
    async refresh() {
        if (this._refreshing) {
            return;
        }
        this._refreshing = true;

        try {
            const now = Date.now();
            const requests = [];

            for (const name of Object.keys(SOURCES)) {
                const cached = readCache(name);
                if (cached && now < cached.expiry && SOURCES[name].isValid(cached.data)) {
                    this.apply(name, cached.data);
                    continue;
                }

                requests.push(
                    fetchSource(SOURCES[name])
                        .then(data => {
                            writeCache(name, data);
                            this.apply(name, data);
                        })
                        .catch(error => {
                            // Keep showing what is already on screen (cached or default)
                            console.error(`Fetching ${name} metadata failed:`, error);
                        })
                );
            }

            await Promise.all(requests);
        } finally {
            this._refreshing = false;
        }
    },

    apply(name, data) {
        if (name === "github") {
            this.applyGithub(data);
        } else if (name === "nuget") {
            this.applyNuget(data);
        }
    },

    applyGithub(github) {
        this.name = github.name || this.name;
        this.fullName = github.full_name || this.fullName;
        this.stargazersCount = github.stargazers_count;
        this.watchersCount = github.watchers_count ?? this.watchersCount;
        this.forksCount = github.forks_count ?? this.forksCount;
    },

    applyNuget(nuget) {
        const packageInfo = nuget.data[0];

        this.version = packageInfo.version || this.version;
        this.authors = packageInfo.authors || this.authors;

        // Neither the GitHub counters nor the download count are surfaced today.
        if (typeof packageInfo.totalDownloads === "number") {
            this.totalDownloads = packageInfo.totalDownloads;
            this.hasDownloads = true;
        }
    }
}
