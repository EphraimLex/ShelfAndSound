import { useEffect, useState } from "react";

export default function ReaderAccount({ reader, setReader }) {
  const [mode, setMode] = useState("login");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [busy, setBusy] = useState(true);
  const [message, setMessage] = useState("");
  const [signOutMessage, setSignOutMessage] = useState("");
  const [error, setError] = useState("");

  const registering = mode === "register";

  // Clear a sign-out confirmation five seconds after it appears.
  useEffect(() => {
    if (!signOutMessage) return;

    const timerId = setTimeout(() => {
      setSignOutMessage("");
    }, 5000);

    return () => clearTimeout(timerId);
  }, [signOutMessage]);

  // Check whether the browser already has a valid sign-in cookie.
  useEffect(() => {
    const controller = new AbortController();

    async function checkSession() {
      try {
        const response = await fetch("/api/auth/manage/info", {
          signal: controller.signal,
        });

        if (response.status === 401) return;
        if (!response.ok) throw new Error();

        setReader(await response.json());
      } catch {
        if (!controller.signal.aborted) {
          setError("Could not check your sign-in status. Is the API running?");
        }
      } finally {
        if (!controller.signal.aborted) setBusy(false);
      }
    }

    checkSession();
    return () => controller.abort();
  }, [setReader]);

  // Mask the password field whenever it is cleared.
  function clearPassword() {
    setPassword("");
    setShowPassword(false);
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setBusy(true);
    setMessage("");
    setSignOutMessage("");
    setError("");

    try {
      const url = registering
        ? "/api/auth/register"
        : "/api/auth/login?useCookies=true";

      const response = await fetch(url, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email: email.trim(), password }),
      });

      if (!response.ok) {
        if (!registering && response.status === 401) {
          clearPassword();
          throw new Error(
            "Couldn’t sign in. New reader? Select “Create an account” to register first. " +
              "Already registered? Check your email and try your password again.",
          );
        }

        const problem = await response.json().catch(() => null);
        const errors = problem?.errors ?? {};
        const validationMessages = Object.values(errors).flat();

        if (validationMessages.length > 0) {
          if (registering) {
            // Keep the email for password corrections. Clear a duplicate email.
            if (errors.DuplicateEmail || errors.DuplicateUserName) {
              setEmail("");
            }

            clearPassword();
          }

          throw new Error(validationMessages.join(" "));
        }

        throw new Error(`The request failed (HTTP ${response.status}).`);
      }

      clearPassword();

      if (registering) {
        setEmail("");
        setMode("login");
        setMessage("Account created. You can sign in whenever you’re ready.");
        return;
      }

      // Read the account associated with the browser's new sign-in cookie.
      const info = await fetch("/api/auth/manage/info");

      if (!info.ok) {
        throw new Error("Sign-in succeeded, but the account check failed.");
      }

      setReader(await info.json());
    } catch (error) {
      setError(
        error instanceof TypeError
          ? "Could not reach the API. Check that it is running."
          : error.message,
      );
    } finally {
      setBusy(false);
    }
  }

  async function handleSignOut() {
    setBusy(true);
    setError("");
    setMessage("");
    setSignOutMessage("");

    try {
      const response = await fetch("/api/auth/logout", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({}),
      });

      let confirmation;

      if (response.status === 401) {
        confirmation = "You are already signed out.";
      } else if (response.ok) {
        const result = await response.json().catch(() => null);
        confirmation = result?.message || "You have signed out successfully.";
      } else {
        throw new Error(
          "We couldn’t complete your sign-out. Please try again.",
        );
      }

      // Show a fresh sign-in form and briefly confirm the sign-out.
      setReader(null);
      setEmail("");
      clearPassword();
      setMode("login");
      setSignOutMessage(confirmation);
    } catch (error) {
      setError(
        error instanceof TypeError
          ? "We couldn’t reach the server to confirm your sign-out. Please try again."
          : error.message,
      );
    } finally {
      setBusy(false);
    }
  }

  function switchMode() {
    setMode(registering ? "login" : "register");
    clearPassword();
    setMessage("");
    setSignOutMessage("");
    setError("");
  }

  return (
    <section className="mt-4" aria-labelledby="account-heading">
      <h2 id="account-heading" className="h4">
        Reader account
      </h2>

      {reader ? (
        <>
          <p>
            Signed in as <strong>{reader.email}</strong>.
          </p>

          <button
            className="btn btn-outline-secondary"
            type="button"
            onClick={handleSignOut}
            disabled={busy}
          >
            {busy ? "Signing out…" : "Sign out"}
          </button>
        </>
      ) : (
        <form onSubmit={handleSubmit}>
          <div className="mb-2">
            <label className="form-label" htmlFor="reader-email">
              Email
            </label>
            <input
              id="reader-email"
              className="form-control"
              type="email"
              autoComplete="email"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              required
            />
          </div>

          <div className="mb-3">
            <label className="form-label" htmlFor="reader-password">
              Password
            </label>
            <input
              id="reader-password"
              className="form-control"
              type={showPassword ? "text" : "password"}
              autoComplete={registering ? "new-password" : "current-password"}
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              required
            />

            <div className="form-check mt-2">
              <input
                id="show-password"
                className="form-check-input"
                type="checkbox"
                checked={showPassword}
                onChange={(event) => setShowPassword(event.target.checked)}
              />
              <label className="form-check-label" htmlFor="show-password">
                Show password
              </label>
            </div>
          </div>

          <button className="btn btn-primary" type="submit" disabled={busy}>
            {registering ? "Register" : "Sign in"}
          </button>

          <button
            className="btn btn-link"
            type="button"
            onClick={switchMode}
            disabled={busy}
          >
            {registering ? "Use an existing account" : "Create an account"}
          </button>
        </form>
      )}

      <p className="mt-2" role="status">
        {signOutMessage || message}
      </p>

      {error && (
        <p className="mt-2 text-danger" role="alert">
          {error}
        </p>
      )}
    </section>
  );
}
