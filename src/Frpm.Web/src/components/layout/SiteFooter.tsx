import React from 'react';
import { GitCommitHorizontal } from 'lucide-react';

function GitHubIcon({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true" className={className}>
      <path d="M12 .5C5.65.5.5 5.65.5 12c0 5.08 3.29 9.39 7.86 10.91.58.11.79-.25.79-.56 0-.28-.01-1.02-.02-2-3.2.7-3.88-1.54-3.88-1.54-.52-1.33-1.28-1.69-1.28-1.69-1.05-.72.08-.7.08-.7 1.16.08 1.77 1.19 1.77 1.19 1.03 1.76 2.7 1.25 3.36.96.1-.75.4-1.25.73-1.54-2.55-.29-5.24-1.28-5.24-5.68 0-1.25.45-2.28 1.18-3.08-.12-.29-.51-1.46.11-3.05 0 0 .97-.31 3.16 1.18a10.9 10.9 0 0 1 5.76 0c2.19-1.49 3.16-1.18 3.16-1.18.62 1.59.23 2.76.11 3.05.74.8 1.18 1.83 1.18 3.08 0 4.41-2.69 5.39-5.26 5.67.41.36.78 1.06.78 2.14 0 1.54-.01 2.79-.01 3.17 0 .31.21.67.8.56A11.51 11.51 0 0 0 23.5 12C23.5 5.65 18.35.5 12 .5Z" />
    </svg>
  );
}

const REPO_URL = 'https://github.com/ling921/frpm';

export function SiteFooter() {
  const rawVersion = typeof __APP_VERSION__ !== 'undefined' ? __APP_VERSION__ : '2.0.0';
  const version = rawVersion.replace(/^v/i, '');
  const commit = typeof __GIT_COMMIT__ !== 'undefined' ? __GIT_COMMIT__ : 'local';
  const hasRealCommit = commit && commit !== 'local' && /^[0-9a-f]{6,40}$/i.test(commit);

  return (
    <footer className="mt-6 pt-3 border-t border-line/70 flex flex-col sm:flex-row sm:items-center justify-between gap-2 text-[11px] text-ink-muted shrink-0">
      <div className="flex items-center gap-2 flex-wrap">
        <a
          href={REPO_URL}
          target="_blank"
          rel="noreferrer"
          className="inline-flex items-center gap-1 font-medium text-ink-secondary hover:text-accent transition-colors"
        >
          <GitHubIcon className="w-3.5 h-3.5" />
          <span>FRPM</span>
        </a>
        <span className="font-mono">v{version}</span>
        {hasRealCommit ? (
          <a
            href={`${REPO_URL}/commit/${commit}`}
            target="_blank"
            rel="noreferrer"
            className="inline-flex items-center gap-0.5 font-mono hover:text-accent transition-colors"
            title={`查看提交 ${commit}`}
          >
            <GitCommitHorizontal className="w-3.5 h-3.5" />
            <span>{commit}</span>
          </a>
        ) : (
          <span className="inline-flex items-center gap-0.5 font-mono">
            <GitCommitHorizontal className="w-3.5 h-3.5" />
            <span>{commit}</span>
          </span>
        )}
        <span className="text-line-strong">·</span>
        <a
          href={`${REPO_URL}/blob/master/LICENSE`}
          target="_blank"
          rel="noreferrer"
          className="hover:text-ink-secondary transition-colors"
        >
          Apache-2.0
        </a>
      </div>

      <div className="flex items-center gap-1.5 flex-wrap">
        <span>Powered by</span>
        <a
          href="https://dotnet.microsoft.com/apps/aspnet"
          target="_blank"
          rel="noreferrer"
          className="hover:text-ink-secondary transition-colors"
        >
          ASP.NET Core
        </a>
        <span>·</span>
        <a
          href="https://react.dev/"
          target="_blank"
          rel="noreferrer"
          className="hover:text-ink-secondary transition-colors"
        >
          React
        </a>
        <span>·</span>
        <a
          href="https://tailwindcss.com/"
          target="_blank"
          rel="noreferrer"
          className="hover:text-ink-secondary transition-colors"
        >
          Tailwind CSS
        </a>
      </div>
    </footer>
  );
}
