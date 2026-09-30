# Worktree ve Başlangıç Branch Haritası

| Rol | Yerel çalışma klasörü | Branch | İlk Issue |
|---|---|---|---|
| Agent 1 — Orchestrator | `C:\Users\Kerim Açıkgöz\Desktop\OTOLEAD\LeadDiscovery` | Göreve göre `coord/*` | [#3 COORD-03](https://github.com/Kerimackgzz/OTOLEAD/issues/3) |
| Agent 2 — Backend | `C:\Users\Kerim Açıkgöz\Desktop\OTOLEAD\worktrees\backend` | `feat/backend-foundation` | [#4 BACK-01](https://github.com/Kerimackgzz/OTOLEAD/issues/4) |
| Agent 3 — Frontend | `C:\Users\Kerim Açıkgöz\Desktop\OTOLEAD\worktrees\frontend` | `feat/frontend-shell` | [#5 FRONT-01](https://github.com/Kerimackgzz/OTOLEAD/issues/5) |
| Agent 4 — AI & Integration | `C:\Users\Kerim Açıkgöz\Desktop\OTOLEAD\worktrees\ai` | `feat/ai-provider-foundation` | [#6 AI-01](https://github.com/Kerimackgzz/OTOLEAD/issues/6) |

## Her görevin başlangıcında

1. GitHub'daki açık Issues/PR'leri ve kendi Issue yorumlarını oku.
2. Güncel `main`, `docs/progress/current-status.md`, `blockers.md`, `decisions.md` ve `docs/api-contracts/` içeriğini kontrol et.
3. Kendi worktree'sinde doğru branch üzerinde ve temiz çalışma ağacında olduğunu doğrula.
4. Paylaşılan dosyaya dokunulacaksa Issue'da açık sahiplik/koordinasyon kaydı olmadan değişiklik yapma.

Başlangıç branch'leri `main` commit `465f591` üzerinden oluşturulup remote'a gönderilmiştir. Her ajan işe başlamadan önce güncel `main` değişikliklerini kendi branch'ine almalıdır.

