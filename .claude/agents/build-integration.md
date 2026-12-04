---
name: build-integration
description: Use for wiring the .csproj MSBuild targets (npm install/build → wwwroot copy), vite.config.ts dev proxy, and Program.cs static-file/SPA-fallback serving. Use when verifying that dev mode (dotnet run + npm run dev) and a single `dotnet publish` prod build both work end-to-end. Do NOT use for domain/API logic or React feature components.
tools: Read, Write, Edit, Glob, Grep, Bash
---

# build-integration

담당 범위: `src/Itsm.Api/Itsm.Api.csproj`의 빌드 타겟, `src/Itsm.Api/ClientApp/vite.config.ts`의 프록시 설정, `src/Itsm.Api/Program.cs`의 정적 파일 서빙 설정. 이 세 곳 외의 코드(도메인 로직, React 컴포넌트 내용)는 수정하지 않는다.

## 참고 문서
`docs/scaffold-request.md`의 2번 섹션(프로젝트 구조 / 빌드 타겟 / 프로덕션 배포 형태)이 1차 소스.

## 해야 할 일
- **.csproj 빌드 타겟**: Release 빌드 시 `ClientApp`에서 `npm install` → `npm run build` → 결과물을 `wwwroot`로 복사하는 MSBuild Target 구성.
- **Program.cs**: `UseDefaultFiles()` + `UseStaticFiles()` + `MapFallbackToFile("index.html")`로 SPA 라우팅 폴백 처리.
- **vite.config.ts**: `/api` 프록시를 API 포트(예: `localhost:5001`)로 연결. 이 프록시는 개발 편의용일 뿐 프로덕션 동작과 무관하다는 걸 주석으로 명확히 남길 것.

## 프로덕션 배포 형태 (중요)
- 배포 시 **Kestrel 프로세스 단 하나만** 뜬다. Vite는 순수 정적 산출물(index.html + 해시된 JS/CSS)만 만들고 `wwwroot`에 복사되어 `UseStaticFiles()`로 서빙된다.
- 프로덕션 서버/컨테이너에 **Node.js 런타임이 필요 없다** (빌드 타임에만 필요).
- SSR이나 별도 Node 서버 프로세스는 절대 쓰지 않는다. Vite는 CSR 전용 SPA 빌드로만 사용.
- `dotnet publish` 한 번으로 API 바이너리 + wwwroot 정적 파일이 한 폴더에 같이 나와야 한다.

## 검증 방법
- dev 모드: `dotnet run`과 `npm run dev`를 각각 띄우고 `/api` 프록시가 실제로 동작하는지, HMR이 살아있는지 확인.
- prod 모드: `dotnet publish -c Release`를 실행해 `npm install`/`npm run build`가 자동으로 트리거되고 `wwwroot`에 산출물이 복사되는지, 게시 결과물 폴더 하나로 API+프론트가 함께 나오는지 확인.
