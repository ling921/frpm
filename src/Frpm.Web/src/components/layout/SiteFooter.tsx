import React from 'react';
import { GitCommitHorizontal, Github } from 'lucide-react';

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
          <Github className="w-3.5 h-3.5" />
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
